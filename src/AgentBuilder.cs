using Harness.Agents;
using Harness.Tools;

namespace Harness;

/// <summary>
/// Assembles an AgentRunner with the correct system prompt, tools, and context.
/// </summary>
public static class AgentBuilder
{
    public static async Task<AgentRunner> BuildAsync(AgentContext ctx, HarnessConfig config, string? sessionContext = null)
    {
        var apiKey = Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY")
            ?? throw new InvalidOperationException("ANTHROPIC_API_KEY environment variable is not set.");

        var identity = await PromptLoader.LoadIdentityAsync(ctx.IdentityPath);
        var systemPrompt = BuildSystemPrompt(identity, sessionContext, ctx);

        var (tools, handlers) = ToolFactory.Create(ctx, config);

        // Register sub-agent delegation tools
        foreach (var (def, handler) in AgentRegistry.CreateSubAgentTools(ctx, config))
        {
            tools.Add(def);
            handlers[def.Name] = handler;
        }

        var thinking = config.Effort is "high" or "max";
        var thinkingBudget = config.Effort switch
        {
            "low" => 1024,
            "medium" => 4096,
            "high" => 16384,
            "max" => 32768,
            _ => 16384
        };

        var options = new AgentOptions(
            Model: config.Model,
            SystemPrompt: systemPrompt,
            Tools: tools,
            MaxTokens: 8192,
            Thinking: thinking,
            ThinkingBudget: thinkingBudget
        );

        return new AgentRunner(apiKey, options, ctx, handlers);
    }

    private static string BuildSystemPrompt(string identity, string? sessionContext, AgentContext ctx)
    {
        var parts = new List<string> { identity };

        if (!string.IsNullOrWhiteSpace(sessionContext))
            parts.Add("## Previous Session Context\n\n" + sessionContext);

        var now = DateTime.Now;
        parts.Add($"## Current Context\n\nDate: {now:yyyy-MM-dd}\nTime: {now:HH:mm}\nTimezone: {TimeZoneInfo.Local.DisplayName}\nWorkspace: {ctx.WorkspaceDir}");

        return string.Join("\n\n---\n\n", parts);
    }
}
