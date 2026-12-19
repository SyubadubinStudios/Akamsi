using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Akamsi.AI.Llm;

/// <summary>
/// Chat Completions-style endpoints: DeepSeek, Azure OpenAI, Ollama (local, offline-capable), OpenRouter, LM Studio…
/// Images are sent as data URLs when the model supports vision; PDFs are not sent natively (a note is added instead).
/// </summary>
public sealed class OpenAiCompatibleProvider : ILlmProvider, IDisposable
{
    private static readonly HttpClient s_shared = new() { Timeout = TimeSpan.FromMinutes(5) };
    private readonly LlmProviderProfile _profile;

    public string DisplayName => $"{_profile.Name} · {Model}";
    public LlmProviderKind Kind => _profile.Kind;
    public string Model => _profile.Model;
    public bool SupportsImages => _profile.Vision;
    public bool SupportsPdf => false;

    public OpenAiCompatibleProvider(LlmProviderProfile profile) => _profile = profile;

    private Uri BuildUri()
    {
        string baseUrl = _profile.Endpoint.TrimEnd('/');
        if (_profile.Kind == LlmProviderKind.AzureOpenAI)
        {
            string version = string.IsNullOrEmpty(_profile.ApiVersion) ? "2024-10-21" : _profile.ApiVersion;
            if (baseUrl.Contains("/chat/completions", StringComparison.OrdinalIgnoreCase)) return new Uri(baseUrl);
            return new Uri($"{baseUrl}/openai/deployments/{Uri.EscapeDataString(_profile.Model)}/chat/completions?api-version={version}");
        }
        if (baseUrl.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase)) return new Uri(baseUrl);
        if (_profile.Kind == LlmProviderKind.Ollama && !baseUrl.EndsWith("/v1", StringComparison.OrdinalIgnoreCase)) baseUrl += "/v1";
        return new Uri(baseUrl + "/chat/completions");
    }

    public async Task<LlmResult> CompleteAsync(LlmRequest request, CancellationToken ct = default)
    {
        try
        {
            var msgs = new JsonArray();
            if (!string.IsNullOrEmpty(request.System)) msgs.Add(new JsonObject { ["role"] = "system", ["content"] = request.System });
            foreach (var m in request.Messages)
            {
                var atts = m.Attachments ?? [];
                if (atts.Count == 0 || m.Role == "assistant")
                {
                    msgs.Add(new JsonObject { ["role"] = m.Role, ["content"] = m.Text });
                    continue;
                }
                var parts = new JsonArray();
                var text = new StringBuilder();
                foreach (var a in atts)
                {
                    switch (a.Kind)
                    {
                        case AttachmentKind.Image when SupportsImages:
                            parts.Add(new JsonObject
                            {
                                ["type"] = "image_url",
                                ["image_url"] = new JsonObject { ["url"] = $"data:{a.MediaType};base64,{Convert.ToBase64String(a.Data)}" },
                            });
                            break;
                        case AttachmentKind.Image:
                            text.AppendLine($"[Image '{a.FileName}' attached, but this model cannot see images.]");
                            break;
                        case AttachmentKind.Pdf:
                            text.AppendLine($"[PDF '{a.FileName}' attached; this provider does not accept PDFs. Use a Claude model, or attach the text instead.]");
                            break;
                        default:
                            text.AppendLine($"<attachment name=\"{a.FileName}\">\n{a.Text}\n</attachment>");
                            break;
                    }
                }
                text.Append(m.Text);
                parts.Add(new JsonObject { ["type"] = "text", ["text"] = text.ToString() });
                msgs.Add(new JsonObject { ["role"] = "user", ["content"] = parts });
            }

            var body = new JsonObject
            {
                ["model"] = _profile.Model,
                ["messages"] = msgs,
                ["max_tokens"] = Math.Min(request.MaxTokens, _profile.MaxOutputTokens),
                ["stream"] = false,
            };
            if (request.JsonOutput) body["response_format"] = new JsonObject { ["type"] = "json_object" };

            using var http = new HttpRequestMessage(HttpMethod.Post, BuildUri())
            {
                Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
            };
            if (!string.IsNullOrEmpty(_profile.ApiKey))
            {
                if (_profile.Kind == LlmProviderKind.AzureOpenAI) http.Headers.Add("api-key", _profile.ApiKey);
                else http.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _profile.ApiKey);
            }
            using var resp = await s_shared.SendAsync(http, ct);
            string json = await resp.Content.ReadAsStringAsync(ct);
            if (!resp.IsSuccessStatusCode)
                return LlmResult.Fail(Model, $"HTTP {(int)resp.StatusCode}: {Truncate(json, 400)}");
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var choice = root.GetProperty("choices")[0];
            string content = choice.GetProperty("message").TryGetProperty("content", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString() ?? "" : "";
            string finish = choice.TryGetProperty("finish_reason", out var f) && f.ValueKind == JsonValueKind.String ? f.GetString() ?? "" : "";
            int inTok = 0, outTok = 0;
            if (root.TryGetProperty("usage", out var u))
            {
                if (u.TryGetProperty("prompt_tokens", out var p)) inTok = p.GetInt32();
                if (u.TryGetProperty("completion_tokens", out var o)) outTok = o.GetInt32();
            }
            return new LlmResult(true, content, Model, null, inTok, outTok, finish);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            return LlmResult.Fail(Model, ex.Message);
        }
    }

    private static string Truncate(string s, int n) => s.Length <= n ? s : s[..n] + "…";

    public void Dispose() { }
}
