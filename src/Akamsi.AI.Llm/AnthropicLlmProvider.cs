using Anthropic.Core;
using Anthropic;
using Anthropic.Models.Beta.Messages;

namespace Akamsi.AI.Llm;

/// <summary>
/// Claude through the official Anthropic C# SDK (beta Messages endpoint so server-side refusal fallbacks can be enabled).
/// Images and PDFs are sent as native content blocks; text files are inlined.
/// </summary>
public sealed class AnthropicLlmProvider : ILlmProvider
{
    private readonly AnthropicClient _client;

    public string DisplayName => $"Claude · {Model}";
    public LlmProviderKind Kind => LlmProviderKind.Anthropic;
    public string Model { get; }
    public bool SupportsImages => true;
    public bool SupportsPdf => true;

    public AnthropicLlmProvider(string apiKey, string model = "claude-opus-5-5", string? workspaceId = null)
    {
        Model = string.IsNullOrWhiteSpace(model) ? "claude-opus-5-5" : model;
        var options = new ClientOptions { ApiKey = apiKey };
        // Keys that are not scoped to a workspace must name one on every request.
        if (!string.IsNullOrWhiteSpace(workspaceId))
            options = options with { ExtraHeaders = new Dictionary<string, string> { ["anthropic-workspace-id"] = workspaceId } };
        _client = new AnthropicClient(options);
    }

    /// <summary>Models whose code should opt into server-side refusal fallbacks.</summary>
    private static bool UsesFallbacks(string model) =>
        model is "claude-opus-5-5" or "claude-opus-5" or "claude-fable-5-2" or "claude-fable-5-1" or "claude-sonnet-5-5";

    public async Task<LlmResult> CompleteAsync(LlmRequest request, CancellationToken ct = default)
    {
        try
        {
            var messages = new List<BetaMessageParam>();
            foreach (var m in request.Messages)
            {
                if (m.Role == "assistant")
                {
                    messages.Add(new BetaAssistantMessageParam { Content = m.Text });
                    continue;
                }
                var blocks = new List<BetaContentBlockParam>();
                foreach (var a in m.Attachments ?? [])
                {
                    switch (a.Kind)
                    {
                        case AttachmentKind.Image:
                            blocks.Add(new BetaImageBlockParam
                            {
                                Source = new BetaBase64ImageSource
                                {
                                    Data = Convert.ToBase64String(a.Data),
                                    MediaType = a.MediaType switch
                                    {
                                        "image/png" => MediaType.ImagePng,
                                        "image/webp" => MediaType.ImageWebP,
                                        "image/gif" => MediaType.ImageGif,
                                        _ => MediaType.ImageJpeg,
                                    },
                                },
                            });
                            break;
                        case AttachmentKind.Pdf:
                            blocks.Add(new BetaRequestDocumentBlock
                            {
                                Source = new BetaBase64PdfSource { Data = Convert.ToBase64String(a.Data) },
                                Title = a.FileName,
                            });
                            break;
                        default:
                            blocks.Add(new BetaTextBlockParam { Text = $"<attachment name=\"{a.FileName}\">\n{a.Text}\n</attachment>" });
                            break;
                    }
                }
                blocks.Add(new BetaTextBlockParam { Text = m.Text });
                messages.Add(new BetaUserMessageParam { Content = blocks });
            }

            var parameters = new MessageCreateParams
            {
                Model = Model,
                MaxTokens = request.MaxTokens,
                System = request.System,
                Messages = messages,
                OutputConfig = new BetaOutputConfig
                {
                    Effort = request.Effort switch { "low" => Effort.Low, "high" => Effort.High, _ => Effort.Medium },
                },
            };
            if (UsesFallbacks(Model))
            {
                parameters = parameters with
                {
                    Betas = ["server-side-fallback-2026-07-01"],
                    Fallbacks = new Default(),
                };
            }

            BetaMessage response = await _client.Beta.Messages.Create(parameters, ct);
            var text = new System.Text.StringBuilder();
            foreach (var block in response.Content)
                if (block.TryPickText(out BetaTextBlock? t)) text.Append(t.Text);
            string stop = response.StopReason?.ToString() ?? "";
            if (stop.Contains("refusal", StringComparison.OrdinalIgnoreCase) && text.Length == 0)
                return LlmResult.Fail(Model, "The model declined this request.");
            return new LlmResult(true, text.ToString(), response.Model.ToString(), null,
                (int)response.Usage.InputTokens, (int)response.Usage.OutputTokens, stop);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            return LlmResult.Fail(Model, ex.Message);
        }
    }
}
