using System.Text.Json;

namespace Harness.Tools;

public static class TaskTools
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    public static IEnumerable<(ToolDefinition Def, Func<JsonElement, AgentContext, Task<string>> Handler)> Create()
    {
        yield return (
            new ToolDefinition("task_list",
                "List tasks. Shows open tasks by default.",
                new InputSchema("object",
                    new Dictionary<string, PropertySchema>
                    {
                        ["all"] = new("boolean", "Show all tasks including closed (default: false)")
                    },
                    [])),
            async (input, ctx) =>
            {
                var showAll = input.TryGetProperty("all", out var a) && a.GetBoolean();
                var tasks = await LoadTasksAsync(ctx);

                var filtered = showAll ? tasks : tasks.Where(t => t.Status == "open").ToList();
                if (filtered.Count == 0)
                    return showAll ? "(no tasks)" : "(no open tasks)";

                return string.Join("\n", filtered.Select(t =>
                {
                    var marker = t.Status switch { "done" => "[x]", "dropped" => "[-]", _ => "[ ]" };
                    return $"{t.Id}. {marker} {t.Text}";
                }));
            }
        );

        yield return (
            new ToolDefinition("task_add",
                "Add a new task.",
                new InputSchema("object",
                    new Dictionary<string, PropertySchema>
                    {
                        ["text"] = new("string", "The task description")
                    },
                    ["text"])),
            async (input, ctx) =>
            {
                var text = input.GetProperty("text").GetString()!;
                var tasks = await LoadTasksAsync(ctx);
                var id = tasks.Count == 0 ? 1 : tasks.Max(t => t.Id) + 1;
                tasks.Add(new TaskItem(id, text, "open", DateTime.UtcNow, null));
                await SaveTasksAsync(ctx, tasks);
                return $"Task {id} added: {text}";
            }
        );

        yield return (
            new ToolDefinition("task_close",
                "Close a task as done or dropped.",
                new InputSchema("object",
                    new Dictionary<string, PropertySchema>
                    {
                        ["id"] = new("integer", "The task ID"),
                        ["status"] = new("string", "Closing status: 'done' or 'dropped'",
                            EnumValues: ["done", "dropped"])
                    },
                    ["id", "status"])),
            async (input, ctx) =>
            {
                var id = input.GetProperty("id").GetInt32();
                var status = input.GetProperty("status").GetString()!;
                var tasks = await LoadTasksAsync(ctx);

                var idx = tasks.FindIndex(t => t.Id == id);
                if (idx < 0) return $"Task {id} not found";

                tasks[idx] = tasks[idx] with { Status = status, Closed = DateTime.UtcNow };
                await SaveTasksAsync(ctx, tasks);
                return $"Task {id} marked as {status}";
            }
        );
    }

    private static string TaskFilePath(AgentContext ctx) =>
        Path.Combine(ctx.MemoryDir, "tasks.json");

    private static async Task<List<TaskItem>> LoadTasksAsync(AgentContext ctx)
    {
        var path = TaskFilePath(ctx);
        if (!File.Exists(path)) return [];

        try
        {
            var json = await File.ReadAllTextAsync(path);
            return JsonSerializer.Deserialize<List<TaskItem>>(json, JsonOpts) ?? [];
        }
        catch { return []; }
    }

    private static async Task SaveTasksAsync(AgentContext ctx, List<TaskItem> tasks)
    {
        await File.WriteAllTextAsync(TaskFilePath(ctx), JsonSerializer.Serialize(tasks, JsonOpts));
    }
}
