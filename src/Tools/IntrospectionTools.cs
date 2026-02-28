using System.Text.Json;

namespace Harness.Tools;

public static class IntrospectionTools
{
    public static IEnumerable<(ToolDefinition Def, Func<JsonElement, AgentContext, Task<string>> Handler)> Create()
    {
        yield return (
            new ToolDefinition("prompt_read",
                "Read your own IDENTITY.md for self-reflection.",
                new InputSchema("object", [], [])),
            async (_, ctx) => await File.ReadAllTextAsync(ctx.IdentityPath)
        );

        yield return (
            new ToolDefinition("prompt_propose",
                "Propose a modification to your IDENTITY.md. Written to proposals file for human review.",
                new InputSchema("object",
                    new Dictionary<string, PropertySchema>
                    {
                        ["proposal"] = new("string", "The proposed change or addition to your identity"),
                        ["reason"] = new("string", "Why you are proposing this change")
                    },
                    ["proposal", "reason"])),
            async (input, ctx) =>
            {
                var proposal = input.GetProperty("proposal").GetString()!;
                var reason = input.GetProperty("reason").GetString()!;
                var path = Path.Combine(ctx.ProposalsDir, $"identity-{DateTime.UtcNow:yyyyMMddHHmmss}.md");

                var content = $"""
                    # Identity Proposal — {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC

                    ## Reason
                    {reason}

                    ## Proposed Change
                    {proposal}
                    """;

                await File.WriteAllTextAsync(path, content);
                return $"Proposal written to {Path.GetFileName(path)} for review.";
            }
        );

        yield return (
            new ToolDefinition("tools_read",
                "Examine available tool definitions.",
                new InputSchema("object", [], [])),
            (_, ctx) =>
            {
                var toolsInfo = "Available tools are provided by the Harness framework.\n" +
                    "See the tools directory in the source for full definitions.";
                return Task.FromResult(toolsInfo);
            }
        );

        yield return (
            new ToolDefinition("tools_propose",
                "Propose a new tool or modification to existing tools.",
                new InputSchema("object",
                    new Dictionary<string, PropertySchema>
                    {
                        ["proposal"] = new("string", "Description of the proposed tool or change"),
                        ["reason"] = new("string", "Why this tool would be useful")
                    },
                    ["proposal", "reason"])),
            async (input, ctx) =>
            {
                var proposal = input.GetProperty("proposal").GetString()!;
                var reason = input.GetProperty("reason").GetString()!;
                var path = Path.Combine(ctx.ProposalsDir, $"tool-{DateTime.UtcNow:yyyyMMddHHmmss}.md");

                var content = $"""
                    # Tool Proposal — {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC

                    ## Reason
                    {reason}

                    ## Proposed Tool
                    {proposal}
                    """;

                await File.WriteAllTextAsync(path, content);
                return $"Tool proposal written to {Path.GetFileName(path)} for review.";
            }
        );

        yield return (
            new ToolDefinition("current_time",
                "Get the current date, time, and timezone.",
                new InputSchema("object", [], [])),
            (_, _) =>
            {
                var now = DateTime.Now;
                return Task.FromResult(
                    $"Date: {now:yyyy-MM-dd}\nTime: {now:HH:mm:ss}\nTimezone: {TimeZoneInfo.Local.DisplayName}\nUTC: {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}");
            }
        );
    }
}
