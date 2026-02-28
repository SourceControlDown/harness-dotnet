namespace Harness.Agents;

public record SubAgentConfig(
    string Name,
    string Model,
    string SystemPrompt,
    int MaxTurns,
    IReadOnlyList<string> AllowedTools
);
