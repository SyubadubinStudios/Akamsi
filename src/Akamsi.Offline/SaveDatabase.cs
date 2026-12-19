using Microsoft.Data.Sqlite;

namespace Akamsi.Offline;

public sealed record SaveSlotInfo(string GameId, int Slot, string Title, DateTime UpdatedUtc, double PlaytimeSeconds, long SizeBytes);

/// <summary>
/// Local SQLite store for everything that must work without internet: save slots (JSON world snapshots),
/// profile/settings key-values, offline-only wallet and a queue of items waiting to sync when back online.
/// WAL mode keeps autosaves from stalling the game loop.
/// </summary>
public sealed class SaveDatabase : IDisposable
{
    public const int SchemaVersion = 1;
    private readonly SqliteConnection _db;
    private readonly Lock _gate = new();

    public string Path { get; }

    public SaveDatabase(string path)
    {
        Path = path;
        if (path != ":memory:") Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path))!);
        _db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadWriteCreate, Pooling = false }.ToString());
        _db.Open();
        Exec("PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL; PRAGMA foreign_keys=ON;");
        Migrate();
    }

    private void Exec(string sql, params (string, object?)[] args)
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (k, v) in args) cmd.Parameters.AddWithValue(k, v ?? DBNull.Value);
        cmd.ExecuteNonQuery();
    }

    private void Migrate()
    {
        Exec("""
            CREATE TABLE IF NOT EXISTS meta(key TEXT PRIMARY KEY, value TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS kv(scope TEXT NOT NULL, key TEXT NOT NULL, value TEXT NOT NULL, PRIMARY KEY(scope, key));
            CREATE TABLE IF NOT EXISTS slots(
                game_id TEXT NOT NULL, slot INTEGER NOT NULL, title TEXT NOT NULL, data TEXT NOT NULL,
                updated_utc TEXT NOT NULL, playtime REAL NOT NULL DEFAULT 0, PRIMARY KEY(game_id, slot));
            CREATE TABLE IF NOT EXISTS offline_wallet(game_id TEXT PRIMARY KEY, coins INTEGER NOT NULL DEFAULT 0);
            CREATE TABLE IF NOT EXISTS sync_queue(
                id INTEGER PRIMARY KEY AUTOINCREMENT, kind TEXT NOT NULL, game_id TEXT NOT NULL, payload TEXT NOT NULL,
                created_utc TEXT NOT NULL, synced INTEGER NOT NULL DEFAULT 0);
            """);
        Exec("INSERT OR IGNORE INTO meta(key, value) VALUES('schema', $v)", ("$v", SchemaVersion.ToString()));
    }

    // ---------- save slots ----------
    public void SaveSlot(string gameId, int slot, string title, string json, double playtimeSeconds)
    {
        lock (_gate)
            Exec("""
                INSERT INTO slots(game_id, slot, title, data, updated_utc, playtime) VALUES($g,$s,$t,$d,$u,$p)
                ON CONFLICT(game_id, slot) DO UPDATE SET title=$t, data=$d, updated_utc=$u, playtime=$p
                """, ("$g", gameId), ("$s", slot), ("$t", title), ("$d", json), ("$u", DateTime.UtcNow.ToString("O")), ("$p", playtimeSeconds));
    }

    public string? LoadSlot(string gameId, int slot)
    {
        lock (_gate)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT data FROM slots WHERE game_id=$g AND slot=$s";
            cmd.Parameters.AddWithValue("$g", gameId);
            cmd.Parameters.AddWithValue("$s", slot);
            return cmd.ExecuteScalar() as string;
        }
    }

    public List<SaveSlotInfo> ListSlots(string? gameId = null)
    {
        lock (_gate)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT game_id, slot, title, updated_utc, playtime, length(data) FROM slots" + (gameId is null ? "" : " WHERE game_id=$g") + " ORDER BY updated_utc DESC";
            if (gameId is not null) cmd.Parameters.AddWithValue("$g", gameId);
            using var r = cmd.ExecuteReader();
            var list = new List<SaveSlotInfo>();
            while (r.Read())
                list.Add(new SaveSlotInfo(r.GetString(0), r.GetInt32(1), r.GetString(2), DateTime.Parse(r.GetString(3)).ToUniversalTime(), r.GetDouble(4), r.GetInt64(5)));
            return list;
        }
    }

    public void DeleteSlot(string gameId, int slot)
    {
        lock (_gate) Exec("DELETE FROM slots WHERE game_id=$g AND slot=$s", ("$g", gameId), ("$s", slot));
    }

    // ---------- key/value (profile, settings) ----------
    public void Set(string scope, string key, string value)
    {
        lock (_gate) Exec("INSERT INTO kv(scope,key,value) VALUES($a,$k,$v) ON CONFLICT(scope,key) DO UPDATE SET value=$v", ("$a", scope), ("$k", key), ("$v", value));
    }

    public string? Get(string scope, string key)
    {
        lock (_gate)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT value FROM kv WHERE scope=$a AND key=$k";
            cmd.Parameters.AddWithValue("$a", scope);
            cmd.Parameters.AddWithValue("$k", key);
            return cmd.ExecuteScalar() as string;
        }
    }

    public string Get(string scope, string key, string fallback) => Get(scope, key) ?? fallback;

    // ---------- offline wallet (never synced to the online economy) ----------
    public long GetOfflineCoins(string gameId)
    {
        lock (_gate)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT coins FROM offline_wallet WHERE game_id=$g";
            cmd.Parameters.AddWithValue("$g", gameId);
            return cmd.ExecuteScalar() is long l ? l : 0;
        }
    }

    public void AddOfflineCoins(string gameId, long delta)
    {
        lock (_gate)
            Exec("INSERT INTO offline_wallet(game_id, coins) VALUES($g, max(0,$d)) ON CONFLICT(game_id) DO UPDATE SET coins = max(0, coins + $d)", ("$g", gameId), ("$d", delta));
    }

    // ---------- sync queue ----------
    public void Enqueue(SyncItem item)
    {
        lock (_gate)
            Exec("INSERT INTO sync_queue(kind, game_id, payload, created_utc) VALUES($k,$g,$p,$c)",
                ("$k", item.Kind), ("$g", item.GameId), ("$p", item.Payload), ("$c", DateTime.UtcNow.ToString("O")));
    }

    public List<(long Id, SyncItem Item)> PendingSync(int max = 100)
    {
        lock (_gate)
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT id, kind, game_id, payload FROM sync_queue WHERE synced=0 ORDER BY id LIMIT $m";
            cmd.Parameters.AddWithValue("$m", max);
            using var r = cmd.ExecuteReader();
            var list = new List<(long, SyncItem)>();
            while (r.Read()) list.Add((r.GetInt64(0), new SyncItem(r.GetString(1), r.GetString(2), r.GetString(3))));
            return list;
        }
    }

    public void MarkSynced(IEnumerable<long> ids)
    {
        lock (_gate)
            foreach (long id in ids) Exec("UPDATE sync_queue SET synced=1 WHERE id=$i", ("$i", id));
    }

    public void Dispose()
    {
        _db.Dispose();
        SqliteConnection.ClearAllPools();
    }
}
