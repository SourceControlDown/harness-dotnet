using System.Text.Json;

namespace Harness.Tools;

/// <summary>
/// Assembles all tool definitions and handlers based on the config.
/// </summary>
public static class ToolFactory
{
    public static (List<ToolDefinition> Tools, Dictionary<string, Func<JsonElement, AgentContext, Task<string>>> Handlers)
        Create(AgentContext ctx, HarnessConfig config)
    {
        var tools = new List<ToolDefinition>();
        var handlers = new Dictionary<string, Func<JsonElement, AgentContext, Task<string>>>();

        void Register(IEnumerable<(ToolDefinition, Func<JsonElement, AgentContext, Task<string>>)> items)
        {
            foreach (var (def, handler) in items)
            {
                tools.Add(def);
                handlers[def.Name] = handler;
            }
        }

        if (config.Tools.Memory)
            Register(MemoryTools.Create());

        if (config.Tools.Workspace)
            Register(WorkspaceTools.Create());

        if (config.Tools.Shell)
            Register(ShellTools.Create());

        if (config.Tools.Web)
            Register(WebTools.Create());

        if (config.Tools.Tasks)
            Register(TaskTools.Create());

        if (config.Tools.Introspection)
            Register(IntrospectionTools.Create());

        if (config.Tools.Models)
            Register(ModelQueryTools.Create());

        return (tools, handlers);
    }

    /// <summary>
    /// Create a restricted tool set for sub-agents (only specific tools by name).
    /// </summary>
    public static (List<ToolDefinition> Tools, Dictionary<string, Func<JsonElement, AgentContext, Task<string>>> Handlers)
        CreateRestricted(AgentContext ctx, HarnessConfig config, IEnumerable<string> allowedTools)
    {
        var (allTools, allHandlers) = Create(ctx, config);
        var allowed = new HashSet<string>(allowedTools);

        return (
            allTools.Where(t => allowed.Contains(t.Name)).ToList(),
            allHandlers.Where(kvp => allowed.Contains(kvp.Key)).ToDictionary(kvp => kvp.Key, kvp => kvp.Value)
        );
    }
}
