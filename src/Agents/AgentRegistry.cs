using System.Text.Json;
using Harness.Tools;

namespace Harness.Agents;

/// <summary>
/// Registry of sub-agents. Creates tool definitions for invoking sub-agents from the main agent.
/// </summary>
public static class AgentRegistry
{
    public static IEnumerable<(ToolDefinition Def, Func<JsonElement, AgentContext, Task<string>> Handler)>
        CreateSubAgentTools(AgentContext ctx, HarnessConfig config)
    {
        var subAgents = new[]
        {
            ResearcherAgent.Create(),
            DeepThinkerAgent.Create(),
            WriterAgent.Create()
        };

        foreach (var agent in subAgents)
        {
            var localAgent = agent; // capture for closure
            yield return (
                new ToolDefinition(
                    $"agent_{localAgent.Name.Replace('-', '_')}",
                    $"Delegate a task to the {localAgent.Name} sub-agent. {GetDescription(localAgent.Name)}",
                    new InputSchema("object",
                        new Dictionary<string, PropertySchema>
                        {
                            ["task"] = new("string", $"The task to give to {localAgent.Name}"),
                            ["context"] = new("string", "Optional context or background information")
                        },
                        ["task"])),
                async (input, agentCtx) =>
                {
                    var task = input.GetProperty("task").GetString()!;
                    var context = input.TryGetProperty("context", out var c) && c.ValueKind == JsonValueKind.String
                        ? c.GetString() : null;

                    var prompt = string.IsNullOrEmpty(context) ? task : $"{context}\n\n---\n\n{task}";

                    var apiKey = Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY")
                        ?? throw new InvalidOperationException("ANTHROPIC_API_KEY not set");

                    var (tools, handlers) = ToolFactory.CreateRestricted(agentCtx, config, localAgent.AllowedTools);

                    var options = new AgentOptions(
                        Model: localAgent.Model,
                        SystemPrompt: localAgent.SystemPrompt,
                        Tools: tools,
                        MaxTokens: 8192,
                        Thinking: localAgent.Model.Contains("opus"),
                        ThinkingBudget: 16384
                    );

                    var runner = new AgentRunner(apiKey, options, agentCtx, handlers);

                    return await runner.RunHeadlessAsync(prompt);
                }
            );
        }
    }

    private static string GetDescription(string name) => name switch
    {
        "researcher" => "Use for information gathering, web research, and reading files.",
        "deep-thinker" => "Use for complex reasoning, analysis, and difficult decisions.",
        "writer" => "Use for producing long-form content, documents, and structured writing.",
        _ => ""
    };
}
