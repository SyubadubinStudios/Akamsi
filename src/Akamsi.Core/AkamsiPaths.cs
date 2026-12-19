namespace Akamsi.Core;

/// <summary>Resolves the asset root (read-only content) and the user data root (saves, logs, settings).</summary>
public static class AkamsiPaths
{
    private static string? s_assets, s_data;

    /// <summary>Folder containing <c>assets/</c>: searched upward from the executable, so it works from source and from publish output.</summary>
    public static string AssetRoot => s_assets ??= DiscoverAssets();

    /// <summary>Per-user writable folder. Overridable with AKAMSI_DATA_DIR.</summary>
    public static string DataRoot => s_data ??= DiscoverData();

    public static string RepoRoot => Directory.GetParent(AssetRoot)?.FullName ?? AppContext.BaseDirectory;

    public static void Override(string? assetRoot = null, string? dataRoot = null)
    {
        if (assetRoot is not null) s_assets = assetRoot;
        if (dataRoot is not null) s_data = dataRoot;
    }

    public static string Asset(params string[] parts) => Path.Combine([AssetRoot, .. parts]);

    private static string DiscoverAssets()
    {
        string? env = Environment.GetEnvironmentVariable("AKAMSI_ASSETS");
        if (!string.IsNullOrEmpty(env) && Directory.Exists(env)) return env;
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(dir.FullName, "assets");
            if (Directory.Exists(Path.Combine(candidate, "shaders"))) return candidate;
            dir = dir.Parent;
        }
        return Path.Combine(AppContext.BaseDirectory, "assets");
    }

    private static string DiscoverData()
    {
        string? env = Environment.GetEnvironmentVariable("AKAMSI_DATA_DIR");
        string root;
        if (!string.IsNullOrEmpty(env)) root = env;
        else
        {
            // Running from a source checkout: keep data next to the repo (ignored by git).
            string repo = Directory.GetParent(AssetRoot)?.FullName ?? "";
            if (File.Exists(Path.Combine(repo, "Akamsi.sln")))
                root = Path.Combine(repo, "userdata");
            else
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                root = Path.Combine(appData, "SyubadubinStudios", "Akamsi");
            }
        }
        Directory.CreateDirectory(root);
        return root;
    }
}
