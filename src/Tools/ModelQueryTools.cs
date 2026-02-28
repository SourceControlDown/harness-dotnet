using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace Harness.Tools;

public static class ModelQueryTools
{
    private static readonly HttpClient Http = new();
    private const string ApiBase = "https://api.anthropic.com/v1/messages";
    private const string AnthropicVersion = "2023-06-01";

    private static readonly Dictionary<string, string> ModelAliases = new()
    {
        ["haiku"] = "claude-haiku-4-5-20251001",
        ["sonnet"] = "claude-sonnet-4-6",
        ["opus"] = "claude-opus-4-6"
    };

    public static IEnumerable<(ToolDefinition Def, Func<JsonElement, AgentContext, Task<string>> Handler)> Create()
    {
        yield return (
            new ToolDefinition("model_query",
                "Query a Claude model with a prompt. Useful for delegating subtasks to specialized models.",
                new InputSchema("object",
                    new Dictionary<string, PropertySchema>
                    {
                        ["prompt"] = new("string", "The prompt to send to the model"),
                        ["model"] = new("string", "Model alias: 'haiku', 'sonnet', or 'opus' (default: haiku)",
                            EnumValues: ["haiku", "sonnet", "opus"]),
                        ["thinking"] = new("string", "Thinking level: 'none', 'low', 'medium', 'high', 'max' (default: none)",
                            EnumValues: ["none", "low", "medium", "high", "max"]),
                        ["system"] = new("string", "Optional system prompt")
                    },
                    ["prompt"])),
            async (input, _) =>
            {
                var prompt = input.GetProperty("prompt").GetString()!;
                var modelAlias = input.TryGetProperty("model", out var m) ? m.GetString() ?? "haiku" : "haiku";
                var thinkingLevel = input.TryGetProperty("thinking", out var t) ? t.GetString() ?? "none" : "none";
                var system = input.TryGetProperty("system", out var s) && s.ValueKind == JsonValueKind.String
                    ? s.GetString() : null;

                var model = ModelAliases.TryGetValue(modelAlias, out var resolved) ? resolved : modelAlias;
                var apiKey = Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY")
                    ?? throw new InvalidOperationException("ANTHROPIC_API_KEY not set");

                var thinkingBudget = thinkingLevel switch
                {
                    "low" => 1024,
                    "medium" => 4096,
                    "high" => 16384,
                    "max" => 32768,
                    _ => 0
                };

                var requestObj = new
                {
                    model,
                    max_tokens = thinkingBudget > 0 ? thinkingBudget + 4096 : 4096,
                    system,
                    messages = new[] { new { role = "user", content = prompt } },
                    thinking = thinkingBudget > 0
                        ? new { type = "enabled", budget_tokens = thinkingBudget }
                        : (object?)null
                };

                var json = JsonSerializer.Serialize(requestObj, new JsonSerializerOptions
                {
                    PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
                    DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
                });

                using var req = new HttpRequestMessage(HttpMethod.Post, ApiBase);
                req.Headers.Add("x-api-key", apiKey);
                req.Headers.Add("anthropic-version", AnthropicVersion);
                req.Content = new StringContent(json, Encoding.UTF8, "application/json");

                using var resp = await Http.SendAsync(req);
                var body = await resp.Content.ReadAsStringAsync();

                if (!resp.IsSuccessStatusCode)
                    return $"Model query failed: HTTP {(int)resp.StatusCode}: {body}";

                using var doc = JsonDocument.Parse(body);
                var text = new StringBuilder();
                if (doc.RootElement.TryGetProperty("content", out var content))
                {
                    foreach (var block in content.EnumerateArray())
                    {
                        if (block.TryGetProperty("type", out var blockType) && blockType.GetString() == "text"
                            && block.TryGetProperty("text", out var blockText))
                            text.Append(blockText.GetString());
                    }
                }

                return text.Length > 0 ? text.ToString() : "(no response)";
            }
        );
    }
}
