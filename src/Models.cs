namespace Harness;

public enum MessageRole { User, Assistant, System }

public record MessageData(MessageRole Role, string Content, string? AgentName = null);

public record SessionMeta(string Id, string Name, DateTime Created, DateTime LastUsed);

public record TaskItem(int Id, string Text, string Status, DateTime Created, DateTime? Closed);

public record HarnessConfig
{
    public string Model { get; init; } = "claude-opus-4-6";
    public string DefaultAgent { get; init; } = "cofounder";
    public ToolsConfig Tools { get; init; } = new();
    public string Effort { get; init; } = "high";
}

public record ToolsConfig
{
    public bool Memory { get; init; } = true;
    public bool Workspace { get; init; } = true;
    public bool Web { get; init; } = true;
    public bool Shell { get; init; } = true;
    public bool Tasks { get; init; } = true;
    public bool Introspection { get; init; } = true;
    public bool Models { get; init; } = true;
}

public record AgentOptions(
    string Model,
    string SystemPrompt,
    List<ToolDefinition> Tools,
    int MaxTokens = 8192,
    bool Thinking = false,
    int ThinkingBudget = 16384
);

public record ToolDefinition(
    string Name,
    string Description,
    InputSchema InputSchema
);

public record InputSchema(
    string Type,
    Dictionary<string, PropertySchema> Properties,
    List<string> Required
);

public record PropertySchema(string Type, string Description, string[]? EnumValues = null);

public record ToolCallResult(string ToolUseId, string Content, bool IsError = false);

public record StreamEvent(StreamEventType Type, string? Text = null, string? ToolName = null,
    string? ToolUseId = null, string? ToolInput = null, string? Thinking = null);

public enum StreamEventType { TextDelta, ToolUseStart, ToolUseDelta, ToolUseEnd, ThinkingDelta, Done }
