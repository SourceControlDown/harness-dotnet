using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Harness;

/// <summary>
/// Core agent runner. Implements the Anthropic messages API tool-use loop manually
/// so we're not locked to a specific SDK version.
/// </summary>
public class AgentRunner
{
    private static readonly HttpClient Http = new();
    private const string ApiBase = "https://api.anthropic.com/v1/messages";
    private const string AnthropicVersion = "2023-06-01";

    private readonly string _apiKey;
    private readonly AgentOptions _options;
    private readonly Dictionary<string, Func<JsonElement, AgentContext, Task<string>>> _toolHandlers;
    private readonly AgentContext _ctx;

    public AgentRunner(string apiKey, AgentOptions options, AgentContext ctx,
        Dictionary<string, Func<JsonElement, AgentContext, Task<string>>> toolHandlers)
    {
        _apiKey = apiKey;
        _options = options;
        _ctx = ctx;
        _toolHandlers = toolHandlers;
    }

    /// <summary>
    /// Run the full agent loop: send message, handle tool calls, stream responses.
    /// Calls onTextDelta for streaming text, onToolCall for tool events, onThinking for thinking blocks.
    /// Returns the final assistant text.
    /// </summary>
    public async Task<string> RunAsync(
        List<MessageData> history,
        string userMessage,
        Func<string, Task> onTextDelta,
        Func<string, string, Task> onToolCall,  // (toolName, toolInput)
        Func<string, Task>? onThinking = null,
        CancellationToken ct = default)
    {
        // Build conversation
        var apiMessages = BuildApiMessages(history, userMessage);
        var finalText = new StringBuilder();

        while (true)
        {
            ct.ThrowIfCancellationRequested();

            var request = BuildRequest(apiMessages);
            var response = await SendAsync(request, ct);

            // Collect all content blocks
            var textBuilder = new StringBuilder();
            var toolCalls = new List<(string id, string name, string input)>();
            var thinkingBuilder = new StringBuilder();

            foreach (var block in response.Content)
            {
                if (block.Type == "text")
                {
                    textBuilder.Append(block.Text);
                    await onTextDelta(block.Text ?? "");
                }
                else if (block.Type == "thinking")
                {
                    thinkingBuilder.Append(block.Thinking);
                    if (onThinking != null)
                        await onThinking(block.Thinking ?? "");
                }
                else if (block.Type == "tool_use")
                {
                    var inputJson = block.Input?.ToJsonString() ?? "{}";
                    toolCalls.Add((block.Id!, block.Name!, inputJson));
                    await onToolCall(block.Name!, inputJson);
                }
            }

            var assistantText = textBuilder.ToString();
            if (!string.IsNullOrEmpty(assistantText))
                finalText.Append(assistantText);

            // Add assistant message to conversation
            apiMessages.Add(new ApiMessage("assistant", response.Content));

            // If no tool calls, we're done
            if (toolCalls.Count == 0 || response.StopReason == "end_turn")
                break;

            // Execute tools and add results
            var toolResults = new List<ApiContentBlock>();
            foreach (var (id, name, input) in toolCalls)
            {
                string result;
                bool isError = false;
                try
                {
                    if (_toolHandlers.TryGetValue(name, out var handler))
                    {
                        var inputElement = JsonSerializer.Deserialize<JsonElement>(input);
                        result = await handler(inputElement, _ctx);
                    }
                    else
                    {
                        result = $"Unknown tool: {name}";
                        isError = true;
                    }
                }
                catch (Exception ex)
                {
                    result = $"Tool error: {ex.Message}";
                    isError = true;
                }

                toolResults.Add(new ApiContentBlock
                {
                    Type = "tool_result",
                    ToolUseId = id,
                    Content = result,
                    IsError = isError
                });
            }

            apiMessages.Add(new ApiMessage("user", toolResults));
        }

        return finalText.ToString();
    }

    /// <summary>
    /// Non-streaming headless run. Returns complete response text.
    /// </summary>
    public async Task<string> RunHeadlessAsync(string userMessage, CancellationToken ct = default)
    {
        var apiMessages = new List<ApiMessage>
        {
            new("user", [new ApiContentBlock { Type = "text", Text = userMessage }])
        };

        var finalText = new StringBuilder();

        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var request = BuildRequest(apiMessages);
            var response = await SendAsync(request, ct);

            var toolCalls = new List<(string id, string name, string input)>();

            foreach (var block in response.Content)
            {
                if (block.Type == "text")
                    finalText.Append(block.Text);
                else if (block.Type == "tool_use")
                    toolCalls.Add((block.Id!, block.Name!, block.Input?.ToJsonString() ?? "{}"));
            }

            apiMessages.Add(new ApiMessage("assistant", response.Content));

            if (toolCalls.Count == 0 || response.StopReason == "end_turn")
                break;

            var results = new List<ApiContentBlock>();
            foreach (var (id, name, input) in toolCalls)
            {
                string result;
                bool isError = false;
                try
                {
                    if (_toolHandlers.TryGetValue(name, out var handler))
                    {
                        var el = JsonSerializer.Deserialize<JsonElement>(input);
                        result = await handler(el, _ctx);
                    }
                    else
                    {
                        result = $"Unknown tool: {name}";
                        isError = true;
                    }
                }
                catch (Exception ex)
                {
                    result = $"Tool error: {ex.Message}";
                    isError = true;
                }

                results.Add(new ApiContentBlock { Type = "tool_result", ToolUseId = id, Content = result, IsError = isError });
            }

            apiMessages.Add(new ApiMessage("user", results));
        }

        return finalText.ToString();
    }

    private List<ApiMessage> BuildApiMessages(List<MessageData> history, string newUserMessage)
    {
        var msgs = new List<ApiMessage>();
        foreach (var m in history)
        {
            if (m.Role == MessageRole.System) continue; // handled as system param
            var role = m.Role == MessageRole.User ? "user" : "assistant";
            msgs.Add(new ApiMessage(role, [new ApiContentBlock { Type = "text", Text = m.Content }]));
        }
        msgs.Add(new ApiMessage("user", [new ApiContentBlock { Type = "text", Text = newUserMessage }]));
        return msgs;
    }

    private object BuildRequest(List<ApiMessage> messages)
    {
        object? thinking = _options.Thinking
            ? new { type = "enabled", budget_tokens = _options.ThinkingBudget }
            : null;

        return new
        {
            model = _options.Model,
            max_tokens = _options.MaxTokens,
            system = _options.SystemPrompt,
            messages = messages.Select(m => new
            {
                role = m.Role,
                content = m.Content.Select(b => BuildContentBlock(b)).ToArray()
            }).ToArray(),
            tools = _options.Tools.Select(t => new
            {
                name = t.Name,
                description = t.Description,
                input_schema = new
                {
                    type = t.InputSchema.Type,
                    properties = t.InputSchema.Properties.ToDictionary(
                        kvp => kvp.Key,
                        kvp => (object)BuildPropertySchema(kvp.Value)),
                    required = t.InputSchema.Required
                }
            }).ToArray(),
            thinking
        };
    }

    private static JsonNode BuildPropertySchema(PropertySchema p)
    {
        var node = new System.Text.Json.Nodes.JsonObject
        {
            ["type"] = p.Type,
            ["description"] = p.Description
        };
        if (p.EnumValues != null)
        {
            var arr = new System.Text.Json.Nodes.JsonArray();
            foreach (var v in p.EnumValues) arr.Add(v);
            node["enum"] = arr;
        }
        return node;
    }

    private object BuildContentBlock(ApiContentBlock b) => b.Type switch
    {
        "text" => new { type = "text", text = b.Text ?? "" },
        "tool_use" => new { type = "tool_use", id = b.Id, name = b.Name, input = b.Input },
        "tool_result" => (object)new { type = "tool_result", tool_use_id = b.ToolUseId, content = b.Content, is_error = b.IsError },
        "thinking" => new { type = "thinking", thinking = b.Thinking },
        _ => new { type = "text", text = "" }
    };

    private async Task<ApiResponse> SendAsync(object request, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(request, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        });

        using var req = new HttpRequestMessage(HttpMethod.Post, ApiBase);
        req.Headers.Add("x-api-key", _apiKey);
        req.Headers.Add("anthropic-version", AnthropicVersion);
        req.Content = new StringContent(json, Encoding.UTF8, "application/json");

        using var resp = await Http.SendAsync(req, ct);

        if (!resp.IsSuccessStatusCode)
        {
            var errBody = await resp.Content.ReadAsStringAsync(ct);
            throw new HttpRequestException($"Anthropic API error {(int)resp.StatusCode}: {errBody}");
        }

        var body = await resp.Content.ReadAsStringAsync(ct);
        return ParseResponse(body);
    }

    private static ApiResponse ParseResponse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var stopReason = root.TryGetProperty("stop_reason", out var sr) ? sr.GetString() : null;
        var blocks = new List<ApiContentBlock>();

        if (root.TryGetProperty("content", out var content))
        {
            foreach (var block in content.EnumerateArray())
            {
                var type = block.TryGetProperty("type", out var t) ? t.GetString() : null;
                var b = new ApiContentBlock { Type = type ?? "text" };

                if (type == "text" && block.TryGetProperty("text", out var txt))
                    b.Text = txt.GetString();
                else if (type == "thinking" && block.TryGetProperty("thinking", out var think))
                    b.Thinking = think.GetString();
                else if (type == "tool_use")
                {
                    b.Id = block.TryGetProperty("id", out var id) ? id.GetString() : null;
                    b.Name = block.TryGetProperty("name", out var n) ? n.GetString() : null;
                    if (block.TryGetProperty("input", out var inp))
                        b.Input = JsonNode.Parse(inp.GetRawText());
                }

                blocks.Add(b);
            }
        }

        return new ApiResponse(stopReason, blocks);
    }
}

// Internal API models
file record ApiMessage(string Role, List<ApiContentBlock> Content);

file record ApiResponse(string? StopReason, List<ApiContentBlock> Content);

file class ApiContentBlock
{
    public string Type { get; set; } = "text";
    public string? Text { get; set; }
    public string? Thinking { get; set; }
    public string? Id { get; set; }
    public string? Name { get; set; }
    public JsonNode? Input { get; set; }
    public string? ToolUseId { get; set; }
    public string? Content { get; set; }
    public bool IsError { get; set; }
}
