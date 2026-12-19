namespace Akamsi.AI.Llm;

public enum LlmProviderKind { Anthropic, OpenAICompatible, AzureOpenAI, DeepSeek, Ollama }

public enum AttachmentKind { Image, Pdf, Text }

/// <summary>A file attached to a prompt: concept art, a reference scene screenshot, a story PDF, a C# script…</summary>
public sealed record LlmAttachment(string FileName, AttachmentKind Kind, string MediaType, byte[] Data)
{
    public const long MaxImageBytes = 5 * 1024 * 1024;
    public const long MaxPdfBytes = 32 * 1024 * 1024;
    public const long MaxTextBytes = 512 * 1024;

    public static readonly string[] ImageExtensions = [".png", ".jpg", ".jpeg", ".webp", ".gif"];
    public static readonly string[] TextExtensions = [".txt", ".md", ".cs", ".json", ".akscene", ".csv", ".xml", ".yaml", ".yml", ".lua", ".glsl", ".vs", ".fs"];

    public string Text => System.Text.Encoding.UTF8.GetString(Data);

    public static bool IsSupported(string path)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        return ImageExtensions.Contains(ext) || TextExtensions.Contains(ext) || ext == ".pdf";
    }

    /// <summary>Loads and validates a file. Throws <see cref="InvalidDataException"/> with a user-facing message on failure.</summary>
    public static LlmAttachment FromFile(string path)
    {
        var info = new FileInfo(path);
        if (!info.Exists) throw new InvalidDataException($"File not found: {path}");
        string ext = info.Extension.ToLowerInvariant();
        if (ImageExtensions.Contains(ext))
        {
            if (info.Length > MaxImageBytes) throw new InvalidDataException($"{info.Name}: image larger than 5 MB.");
            string mt = ext switch { ".png" => "image/png", ".webp" => "image/webp", ".gif" => "image/gif", _ => "image/jpeg" };
            return new LlmAttachment(info.Name, AttachmentKind.Image, mt, File.ReadAllBytes(path));
        }
        if (ext == ".pdf")
        {
            if (info.Length > MaxPdfBytes) throw new InvalidDataException($"{info.Name}: PDF larger than 32 MB.");
            return new LlmAttachment(info.Name, AttachmentKind.Pdf, "application/pdf", File.ReadAllBytes(path));
        }
        if (TextExtensions.Contains(ext))
        {
            if (info.Length > MaxTextBytes) throw new InvalidDataException($"{info.Name}: text file larger than 512 KB.");
            return new LlmAttachment(info.Name, AttachmentKind.Text, "text/plain", File.ReadAllBytes(path));
        }
        throw new InvalidDataException($"{info.Name}: unsupported file type ({ext}).");
    }
}

public sealed record LlmMessage(string Role, string Text, IReadOnlyList<LlmAttachment>? Attachments = null)
{
    public static LlmMessage User(string text, IReadOnlyList<LlmAttachment>? attachments = null) => new("user", text, attachments);
    public static LlmMessage Assistant(string text) => new("assistant", text);
}

public sealed class LlmRequest
{
    public string System { get; init; } = "";
    public List<LlmMessage> Messages { get; init; } = [];
    public int MaxTokens { get; init; } = 16000;
    /// <summary>Ask for a single JSON object. Providers that support it enforce it natively.</summary>
    public bool JsonOutput { get; init; }
    /// <summary>Optional JSON schema (used by providers with structured outputs).</summary>
    public string? JsonSchema { get; init; }
    /// <summary>Lower effort for quick replies (NPC barks), higher for scene building.</summary>
    public string Effort { get; init; } = "medium";
}

public sealed record LlmResult(bool Ok, string Text, string Model, string? Error = null, int InputTokens = 0, int OutputTokens = 0, string? StopReason = null)
{
    public static LlmResult Fail(string model, string error) => new(false, "", model, error);
}

public interface ILlmProvider
{
    string DisplayName { get; }
    LlmProviderKind Kind { get; }
    string Model { get; }
    bool SupportsImages { get; }
    bool SupportsPdf { get; }
    Task<LlmResult> CompleteAsync(LlmRequest request, CancellationToken ct = default);
}
