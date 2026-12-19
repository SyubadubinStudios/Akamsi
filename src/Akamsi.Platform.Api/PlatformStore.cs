using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace Akamsi.Platform.Api;

public sealed record Account(long Id, string Name, bool Moderator, bool Child, long Coins, long Stars);
public sealed record Experience(long Id, long OwnerId, string Owner, string Title, string Description, string Status, string? ModNote,
    long Plays, double Rating, int Ratings, DateTime CreatedUtc);
public sealed record StoreItem(string Id, string Name, long PriceCoins, string Kind);

/// <summary>
/// Persistence for the platform. SQLite keeps the service self-contained for development and small deployments; the
/// production plan (solution-design.md) swaps in PostgreSQL behind this same class.
/// </summary>
public sealed class PlatformStore : IDisposable
{
    private readonly SqliteConnection _db;
    private readonly Lock _lock = new();

    /// <summary>Cosmetic, non-gameplay items only: no pay-to-win, no gacha.</summary>
    public static readonly StoreItem[] Catalog =
    [
        new("peci-hitam", "Peci Hitam", 120, "cosmetic"),
        new("batik-parang", "Batik Parang", 200, "cosmetic"),
        new("sarung-kotak", "Sarung Kotak", 150, "cosmetic"),
        new("emote-joget", "Emote Joget", 90, "emote"),
        new("angkot-stiker", "Stiker Angkot", 60, "decoration"),
    ];

    public PlatformStore(string path)
    {
        _db = new SqliteConnection($"Data Source={path}");
        _db.Open();
        Exec("""
            PRAGMA journal_mode=WAL;
            CREATE TABLE IF NOT EXISTS accounts(id INTEGER PRIMARY KEY, name TEXT UNIQUE COLLATE NOCASE, pw_hash BLOB, pw_salt BLOB,
              moderator INTEGER DEFAULT 0, child INTEGER DEFAULT 0, coins INTEGER DEFAULT 0, stars INTEGER DEFAULT 0, created TEXT);
            CREATE TABLE IF NOT EXISTS tokens(hash BLOB PRIMARY KEY, account INTEGER, expires TEXT);
            CREATE TABLE IF NOT EXISTS experiences(id INTEGER PRIMARY KEY, owner INTEGER, title TEXT, description TEXT, scene TEXT,
              status TEXT, mod_note TEXT, plays INTEGER DEFAULT 0, rating_sum INTEGER DEFAULT 0, ratings INTEGER DEFAULT 0, created TEXT);
            CREATE TABLE IF NOT EXISTS ratings(experience INTEGER, account INTEGER, stars INTEGER, PRIMARY KEY(experience, account));
            CREATE TABLE IF NOT EXISTS reports(id INTEGER PRIMARY KEY, experience INTEGER, account INTEGER, reason TEXT, created TEXT);
            CREATE TABLE IF NOT EXISTS inventory(account INTEGER, item TEXT, PRIMARY KEY(account, item));
            CREATE TABLE IF NOT EXISTS scores(game TEXT, player TEXT, score INTEGER, created TEXT);
            CREATE TABLE IF NOT EXISTS sync(account INTEGER, kind TEXT, game TEXT, payload TEXT, created TEXT);
            """);
    }

    private void Exec(string sql, params (string, object?)[] ps)
    {
        using var c = Cmd(sql, ps);
        c.ExecuteNonQuery();
    }

    private SqliteCommand Cmd(string sql, params (string Name, object? Value)[] ps)
    {
        var c = _db.CreateCommand();
        c.CommandText = sql;
        foreach (var (n, v) in ps) c.Parameters.AddWithValue(n, v ?? DBNull.Value);
        return c;
    }

    private static string Now => DateTime.UtcNow.ToString("O");

    // ---------------------------------------------------------------- accounts
    private static byte[] Hash(string pw, byte[] salt) => Rfc2898DeriveBytes.Pbkdf2(pw, salt, 120_000, HashAlgorithmName.SHA256, 32);

    public Account? Register(string name, string password, bool child, bool moderator)
    {
        lock (_lock)
        {
            var salt = RandomNumberGenerator.GetBytes(16);
            try
            {
                Exec("INSERT INTO accounts(name,pw_hash,pw_salt,moderator,child,coins,created) VALUES($n,$h,$s,$m,$c,100,$t)",
                    ("$n", name), ("$h", Hash(password, salt)), ("$s", salt), ("$m", moderator ? 1 : 0), ("$c", child ? 1 : 0), ("$t", Now));
            }
            catch (SqliteException e) when (e.SqliteErrorCode == 19) { return null; } // name taken
            return FindByName(name);
        }
    }

    public Account? FindByName(string name)
    {
        using var c = Cmd("SELECT id,name,moderator,child,coins,stars FROM accounts WHERE name=$n", ("$n", name));
        using var r = c.ExecuteReader();
        return r.Read() ? new Account(r.GetInt64(0), r.GetString(1), r.GetInt64(2) == 1, r.GetInt64(3) == 1, r.GetInt64(4), r.GetInt64(5)) : null;
    }

    public Account? Get(long id)
    {
        using var c = Cmd("SELECT id,name,moderator,child,coins,stars FROM accounts WHERE id=$i", ("$i", id));
        using var r = c.ExecuteReader();
        return r.Read() ? new Account(r.GetInt64(0), r.GetString(1), r.GetInt64(2) == 1, r.GetInt64(3) == 1, r.GetInt64(4), r.GetInt64(5)) : null;
    }

    public string? Login(string name, string password)
    {
        lock (_lock)
        {
            using var c = Cmd("SELECT id,pw_hash,pw_salt FROM accounts WHERE name=$n", ("$n", name));
            using var r = c.ExecuteReader();
            if (!r.Read()) { Hash(password, new byte[16]); return null; } // equalise timing
            long id = r.GetInt64(0);
            var hash = (byte[])r[1];
            var salt = (byte[])r[2];
            if (!CryptographicOperations.FixedTimeEquals(hash, Hash(password, salt))) return null;
            string token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
            Exec("INSERT INTO tokens(hash,account,expires) VALUES($h,$a,$e)", ("$h", SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token))), ("$a", id),
                ("$e", DateTime.UtcNow.AddDays(7).ToString("O")));
            return token;
        }
    }

    public Account? FromToken(string token)
    {
        using var c = Cmd("SELECT account,expires FROM tokens WHERE hash=$h", ("$h", SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token))));
        using var r = c.ExecuteReader();
        if (!r.Read() || DateTime.Parse(r.GetString(1)).ToUniversalTime() < DateTime.UtcNow) return null;
        return Get(r.GetInt64(0));
    }

    // ---------------------------------------------------------------- experiences
    public long Publish(long owner, string title, string description, string scene)
    {
        lock (_lock)
        {
            Exec("INSERT INTO experiences(owner,title,description,scene,status,created) VALUES($o,$t,$d,$s,'pending',$c)",
                ("$o", owner), ("$t", title), ("$d", description), ("$s", scene), ("$c", Now));
            using var c = Cmd("SELECT last_insert_rowid()");
            return (long)c.ExecuteScalar()!;
        }
    }

    private const string ExpSelect = "SELECT e.id,e.owner,a.name,e.title,e.description,e.status,e.mod_note,e.plays,e.rating_sum,e.ratings,e.created FROM experiences e JOIN accounts a ON a.id=e.owner";

    private static Experience ReadExp(SqliteDataReader r) => new(r.GetInt64(0), r.GetInt64(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5),
        r.IsDBNull(6) ? null : r.GetString(6), r.GetInt64(7), r.GetInt64(9) == 0 ? 0 : Math.Round(r.GetInt64(8) / (double)r.GetInt64(9), 2), (int)r.GetInt64(9),
        DateTime.Parse(r.GetString(10)).ToUniversalTime());

    public List<Experience> Discover(string? query, string sort, int limit)
    {
        string order = sort switch { "new" => "e.created DESC", "rating" => "(CAST(e.rating_sum AS REAL)/MAX(e.ratings,1)) DESC, e.ratings DESC", _ => "e.plays DESC" };
        using var c = Cmd($"{ExpSelect} WHERE e.status='approved' AND ($q IS NULL OR e.title LIKE $q OR e.description LIKE $q) ORDER BY {order} LIMIT $l",
            ("$q", string.IsNullOrWhiteSpace(query) ? null : "%" + query.Trim() + "%"), ("$l", Math.Clamp(limit, 1, 100)));
        using var r = c.ExecuteReader();
        var list = new List<Experience>();
        while (r.Read()) list.Add(ReadExp(r));
        return list;
    }

    public List<Experience> ByStatus(string status)
    {
        using var c = Cmd($"{ExpSelect} WHERE e.status=$s ORDER BY e.created", ("$s", status));
        using var r = c.ExecuteReader();
        var list = new List<Experience>();
        while (r.Read()) list.Add(ReadExp(r));
        return list;
    }

    public Experience? GetExperience(long id)
    {
        using var c = Cmd($"{ExpSelect} WHERE e.id=$i", ("$i", id));
        using var r = c.ExecuteReader();
        return r.Read() ? ReadExp(r) : null;
    }

    public string? Scene(long id)
    {
        using var c = Cmd("SELECT scene FROM experiences WHERE id=$i", ("$i", id));
        return c.ExecuteScalar() as string;
    }

    public void SetStatus(long id, string status, string? note) => Exec("UPDATE experiences SET status=$s, mod_note=$n WHERE id=$i", ("$s", status), ("$n", note), ("$i", id));
    public void CountPlay(long id) => Exec("UPDATE experiences SET plays=plays+1 WHERE id=$i AND status='approved'", ("$i", id));

    public void Rate(long id, long account, int stars)
    {
        lock (_lock)
        {
            using var old = Cmd("SELECT stars FROM ratings WHERE experience=$e AND account=$a", ("$e", id), ("$a", account));
            object? prev = old.ExecuteScalar();
            if (prev is long p) Exec("UPDATE experiences SET rating_sum=rating_sum-$p+$s WHERE id=$e", ("$p", p), ("$s", stars), ("$e", id));
            else Exec("UPDATE experiences SET rating_sum=rating_sum+$s, ratings=ratings+1 WHERE id=$e", ("$s", stars), ("$e", id));
            Exec("INSERT OR REPLACE INTO ratings(experience,account,stars) VALUES($e,$a,$s)", ("$e", id), ("$a", account), ("$s", stars));
        }
    }

    /// <summary>Files a report; three reports send an approved experience back to the moderation queue.</summary>
    public int Report(long id, long account, string reason)
    {
        lock (_lock)
        {
            Exec("INSERT INTO reports(experience,account,reason,created) VALUES($e,$a,$r,$c)", ("$e", id), ("$a", account), ("$r", reason), ("$c", Now));
            using var c = Cmd("SELECT COUNT(DISTINCT account) FROM reports WHERE experience=$e", ("$e", id));
            int n = (int)(long)c.ExecuteScalar()!;
            if (n >= 3) Exec("UPDATE experiences SET status='pending', mod_note='Auto-hidden after 3 reports' WHERE id=$e AND status='approved'", ("$e", id));
            return n;
        }
    }

    // ---------------------------------------------------------------- economy (server-authoritative)
    public (bool Ok, string Message, long Coins) Purchase(long account, string itemId)
    {
        lock (_lock)
        {
            var item = Catalog.FirstOrDefault(i => i.Id == itemId);
            if (item is null) return (false, "Unknown item.", Get(account)?.Coins ?? 0);
            using (var own = Cmd("SELECT 1 FROM inventory WHERE account=$a AND item=$i", ("$a", account), ("$i", itemId)))
                if (own.ExecuteScalar() is not null) return (false, "Already owned.", Get(account)!.Coins);
            using var tx = _db.BeginTransaction();
            using var c = Cmd("UPDATE accounts SET coins=coins-$p WHERE id=$a AND coins>=$p", ("$p", item.PriceCoins), ("$a", account));
            c.Transaction = tx;
            if (c.ExecuteNonQuery() == 0) { tx.Rollback(); return (false, "Not enough Koin Kampung.", Get(account)!.Coins); }
            using var ins = Cmd("INSERT INTO inventory(account,item) VALUES($a,$i)", ("$a", account), ("$i", itemId));
            ins.Transaction = tx;
            ins.ExecuteNonQuery();
            tx.Commit();
            return (true, "Purchased.", Get(account)!.Coins);
        }
    }

    public List<string> Inventory(long account)
    {
        using var c = Cmd("SELECT item FROM inventory WHERE account=$a ORDER BY item", ("$a", account));
        using var r = c.ExecuteReader();
        var list = new List<string>();
        while (r.Read()) list.Add(r.GetString(0));
        return list;
    }

    /// <summary>Soft currency earned in verified online play, granted by a game server only.</summary>
    public long GrantCoins(string name, long amount)
    {
        Exec("UPDATE accounts SET coins=coins+$c WHERE name=$n", ("$c", Math.Clamp(amount, 0, 1000)), ("$n", name));
        return FindByName(name)?.Coins ?? 0;
    }

    // ---------------------------------------------------------------- leaderboards & sync
    public void Score(string game, string player, long score) => Exec("INSERT INTO scores(game,player,score,created) VALUES($g,$p,$s,$c)", ("$g", game), ("$p", player), ("$s", score), ("$c", Now));

    public List<(string Player, long Score)> Top(string game, int limit)
    {
        using var c = Cmd("SELECT player, MAX(score) s FROM scores WHERE game=$g GROUP BY player ORDER BY s DESC LIMIT $l", ("$g", game), ("$l", Math.Clamp(limit, 1, 100)));
        using var r = c.ExecuteReader();
        var list = new List<(string, long)>();
        while (r.Read()) list.Add((r.GetString(0), r.GetInt64(1)));
        return list;
    }

    public void StoreSync(long account, string kind, string game, string payload) =>
        Exec("INSERT INTO sync(account,kind,game,payload,created) VALUES($a,$k,$g,$p,$c)", ("$a", account), ("$k", kind), ("$g", game), ("$p", payload), ("$c", Now));

    public void Dispose() => _db.Dispose();
}
