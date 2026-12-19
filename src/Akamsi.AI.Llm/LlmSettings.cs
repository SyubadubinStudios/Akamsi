using System.Text.Json;
using System.Text.Json.Serialization;

namespace Akamsi.AI.Llm;

/// <summary>One configured provider + model, selectable in Studio's model picker.</summary>
public sealed class LlmProviderProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "";
    public LlmProviderKind Kind { get; set; }
    public string Model { get; set; } = "";
    public string Endpoint { get; set; } = "";
    public string? ApiVersion { get; set; }
    /// <summary>Stored only in the user's local data folder, never in projects or published games.</summary>
    public string ApiKey { get; set; } = "";
    public bool Vision { get; set; } = true;
    /// <summary>Anthropic: workspace id for API keys that are not scoped to a workspace (sent as anthropic-workspace-id).</summary>
    public string? WorkspaceId { get; set; }
    public int MaxOutputTokens { get; set; } = 16000;

    /// <summary>True when the key came from an environment variable or key file: it lives in memory only and is never saved.</summary>
    [JsonIgnore] public bool KeyIsTransient { get; set; }
    /// <summary>Usable: has a key (and, for Azure, an endpoint), or is local Ollama.</summary>
    [JsonIgnore] public bool HasKey => Kind == LlmProviderKind.Ollama ||
        (!string.IsNullOrWhiteSpace(ApiKey) && (Kind != LlmProviderKind.AzureOpenAI || Uri.IsWellFormedUriString(Endpoint, UriKind.Absolute)));
}

/// <summary>Persistent LLM configuration (data folder: llm-settings.json).</summary>
public sealed class LlmSettings
{
    public List<LlmProviderProfile> Profiles { get; set; } = [];
    public string? SelectedProfileId { get; set; }
    public bool NpcDialogueEnabled { get; set; }
    public string? NpcProfileId { get; set; }

    [JsonIgnore] public string? FilePath { get; private set; }

    /// <summary>Claude models offered in the picker (the first is the default).</summary>
    public static readonly (string Id, string Label)[] ClaudeModels =
    [
        ("claude-opus-5-5", "Claude Opus 5.5"),
        ("claude-sonnet-5-5", "Claude Sonnet 5.5"),
        ("claude-haiku-5-5", "Claude Haiku 5.5"),
        ("claude-fable-5-2", "Claude Fable 5.2"),
    ];

    public LlmProviderProfile? Selected => Profiles.Find(p => p.Id == SelectedProfileId) ?? Profiles.Find(p => p.HasKey);

    public static LlmSettings Load(string path)
    {
        LlmSettings s;
        try { s = File.Exists(path) ? JsonSerializer.Deserialize(File.ReadAllText(path), LlmJsonContext.Default.LlmSettings) ?? new() : new(); }
        catch (JsonException) { s = new(); }
        s.FilePath = path;
        s.EnsureDefaults();
        return s;
    }

    public void Save()
    {
        if (FilePath is null) return;
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        // Never persist keys imported from the environment or a developer key file.
        var stash = Profiles.Where(p => p.KeyIsTransient).Select(p => (p, p.ApiKey)).ToList();
        var wstash = Profiles.Where(p => p.KeyIsTransient).Select(p => (p, p.WorkspaceId)).ToList();
        foreach (var (p, _) in stash) { p.ApiKey = ""; p.WorkspaceId = null; }
        try { File.WriteAllText(FilePath, JsonSerializer.Serialize(this, LlmJsonContext.Default.LlmSettings)); }
        finally
        {
            foreach (var (p, k) in stash) p.ApiKey = k;
            foreach (var (p, w) in wstash) p.WorkspaceId = w;
        }
    }

    /// <summary>Adds the built-in provider templates (keys empty) so the picker always lists the options.</summary>
    public void EnsureDefaults()
    {
        void Ensure(string name, LlmProviderKind kind, string model, string endpoint, bool vision)
        {
            if (Profiles.Exists(p => p.Kind == kind && p.Model == model)) return;
            Profiles.Add(new LlmProviderProfile { Name = name, Kind = kind, Model = model, Endpoint = endpoint, Vision = vision });
        }
        foreach (var (id, label) in ClaudeModels) Ensure(label, LlmProviderKind.Anthropic, id, "https://api.anthropic.com", true);
        Ensure("DeepSeek", LlmProviderKind.DeepSeek, "deepseek-chat", "https://api.deepseek.com", false);
        Ensure("Azure OpenAI", LlmProviderKind.AzureOpenAI, "gpt-4o", "", true);
        Ensure("Ollama (lokal)", LlmProviderKind.Ollama, "llama3.2", "http://localhost:11434", false);
        SelectedProfileId ??= BestKeyed()?.Id ?? Profiles[0].Id;
    }

    /// <summary>First Claude profile with a key, then any cloud profile with a key, then local Ollama.</summary>
    private LlmProviderProfile? BestKeyed() =>
        Profiles.Find(p => p.Kind == LlmProviderKind.Anthropic && p.HasKey)
        ?? Profiles.Find(p => p.Kind != LlmProviderKind.Ollama && p.HasKey)
        ?? Profiles.Find(p => p.HasKey);

    public void SetWorkspace(string workspaceId)
    {
        foreach (var p in Profiles.Where(p => p.Kind == LlmProviderKind.Anthropic)) p.WorkspaceId = workspaceId;
    }

    /// <summary>Copies the API key to every profile of the same provider kind.</summary>
    public void SetKey(LlmProviderKind kind, string key, string? endpoint = null, bool transient = false)
    {
        foreach (var p in Profiles.Where(p => p.Kind == kind))
        {
            p.ApiKey = key;
            p.KeyIsTransient = transient;
            if (!string.IsNullOrEmpty(endpoint)) p.Endpoint = endpoint;
        }
    }

    /// <summary>
    /// Picks up keys from environment variables (ANTHROPIC_API_KEY, DEEPSEEK_API_KEY, AZURE_OPENAI_API_KEY + AZURE_OPENAI_ENDPOINT)
    /// and, if <c>AKAMSI_LLM_KEYFILE</c> points to a developer key file, from "label: value" lines in it.
    /// Keys are never logged.
    /// </summary>
    public int ImportFromEnvironment()
    {
        int n = 0;
        string? Env(string k) => Environment.GetEnvironmentVariable(k) is { Length: > 0 } v ? v : null;
        if (Env("ANTHROPIC_API_KEY") is { } ak) { SetKey(LlmProviderKind.Anthropic, ak, transient: true); n++; }
        if (Env("ANTHROPIC_WORKSPACE_ID") is { } ws) SetWorkspace(ws);
        if (Env("DEEPSEEK_API_KEY") is { } dk) { SetKey(LlmProviderKind.DeepSeek, dk, transient: true); n++; }
        if (Env("AZURE_OPENAI_API_KEY") is { } az) { SetKey(LlmProviderKind.AzureOpenAI, az, Env("AZURE_OPENAI_ENDPOINT"), transient: true); n++; }
        if (Env("AKAMSI_LLM_KEYFILE") is { } file && File.Exists(file)) n += ImportKeyFile(file);
        if (n > 0)
        {
            // A cloud profile with a real key beats the always-available local Ollama default.
            if (Selected is null || !Selected.HasKey || Selected.Kind == LlmProviderKind.Ollama) SelectedProfileId = BestKeyed()?.Id ?? SelectedProfileId;
        }
        return n;
    }

    /// <summary>Best-effort parser for a developer key file ("Label: value" / "export NAME=value" lines).</summary>
    public int ImportKeyFile(string path)
    {
        int found = 0;
        string? workspace = null;
        string? deepSeekKey = null, deepSeekEndpoint = null, azureKey = null, azureEndpoint = null;
        foreach (string raw in File.ReadLines(path))
        {
            string line = raw.Trim();
            if (line.Length == 0) continue;
            int anth = line.IndexOf("sk-ant-", StringComparison.Ordinal);
            if (anth >= 0)
            {
                string key = line[anth..].Split([' ', '"', '\'', ','], StringSplitOptions.RemoveEmptyEntries)[0];
                SetKey(LlmProviderKind.Anthropic, key, transient: true);
                found++;
                continue;
            }
            int sep = line.IndexOfAny([':', '=']);
            if (sep <= 0) continue;
            string label = line[..sep].Trim().ToLowerInvariant();
            string value = line[(sep + 1)..].Trim().Trim('"', '\'');
            if (label.StartsWith("http")) continue;
            if (label.Replace("_", "").Replace(" ", "").Contains("workspaceid") && value.StartsWith("wrkspc_", StringComparison.Ordinal)) { workspace = value; continue; }
            if (label.Contains("deep seek api key") || label.Contains("deepseek_api_key")) deepSeekKey = value;
            else if (label.Contains("deep seek endpoint") || label.Contains("deepseek_endpoint")) deepSeekEndpoint = value;
            else if (label.Contains("azure_openai_api_key")) azureKey = value;
            else if (label.Contains("azure_openai_endpoint")) azureEndpoint = value;
        }
        if (workspace is not null) SetWorkspace(workspace);
        if (deepSeekKey is not null) { SetKey(LlmProviderKind.DeepSeek, deepSeekKey, deepSeekEndpoint, transient: true); found++; }
        if (azureKey is not null && azureEndpoint is not null) { SetKey(LlmProviderKind.AzureOpenAI, azureKey, azureEndpoint, transient: true); found++; }
        return found;
    }
}

public static class LlmProviderFactory
{
    public static ILlmProvider? Create(LlmProviderProfile? profile)
    {
        if (profile is null || !profile.HasKey) return null;
        return profile.Kind switch
        {
            LlmProviderKind.Anthropic => new AnthropicLlmProvider(profile.ApiKey, profile.Model, profile.WorkspaceId),
            _ => new OpenAiCompatibleProvider(profile),
        };
    }
}

[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(LlmSettings))]
internal partial class LlmJsonContext : JsonSerializerContext;
