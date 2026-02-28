using System.Text.Json;

namespace Harness.Tools;

public static class MemoryTools
{
    public static IEnumerable<(ToolDefinition Def, Func<JsonElement, AgentContext, Task<string>> Handler)> Create()
    {
        yield return (
            new ToolDefinition("memory_list",
                "List all memory files. Use this to see what information has been persisted.",
                new InputSchema("object", [], [])),
            async (_, ctx) =>
            {
                var files = Directory.GetFiles(ctx.MemoryDir)
                    .Where(f => !Path.GetFileName(f).StartsWith('.'))
                    .Select(f => Path.GetFileName(f))
                    .OrderBy(f => f)
                    .ToList();

                return files.Count == 0
                    ? "(no memory files)"
                    : string.Join("\n", files);
            }
        );

        yield return (
            new ToolDefinition("memory_read",
                "Read the contents of a memory file.",
                new InputSchema("object",
                    new Dictionary<string, PropertySchema>
                    {
                        ["filename"] = new("string", "The memory filename to read")
                    },
                    ["filename"])),
            async (input, ctx) =>
            {
                var filename = input.GetProperty("filename").GetString()!;
                ValidatePath(filename);
                var path = Path.Combine(ctx.MemoryDir, filename);

                if (!File.Exists(path))
                    return $"Memory file not found: {filename}";

                return await File.ReadAllTextAsync(path);
            }
        );

        yield return (
            new ToolDefinition("memory_write",
                "Write content to a memory file, creating or replacing it. What's not on disk doesn't persist.",
                new InputSchema("object",
                    new Dictionary<string, PropertySchema>
                    {
                        ["filename"] = new("string", "The memory filename to write"),
                        ["content"] = new("string", "The content to write")
                    },
                    ["filename", "content"])),
            async (input, ctx) =>
            {
                var filename = input.GetProperty("filename").GetString()!;
                var content = input.GetProperty("content").GetString()!;
                ValidatePath(filename);
                await File.WriteAllTextAsync(Path.Combine(ctx.MemoryDir, filename), content);
                return $"Written to {filename}";
            }
        );

        yield return (
            new ToolDefinition("memory_replace",
                "Find and replace a string in a memory file.",
                new InputSchema("object",
                    new Dictionary<string, PropertySchema>
                    {
                        ["filename"] = new("string", "The memory filename"),
                        ["find"] = new("string", "The string to find"),
                        ["replace"] = new("string", "The replacement string")
                    },
                    ["filename", "find", "replace"])),
            async (input, ctx) =>
            {
                var filename = input.GetProperty("filename").GetString()!;
                var find = input.GetProperty("find").GetString()!;
                var replace = input.GetProperty("replace").GetString()!;
                ValidatePath(filename);
                var path = Path.Combine(ctx.MemoryDir, filename);

                if (!File.Exists(path))
                    return $"Memory file not found: {filename}";

                var content = await File.ReadAllTextAsync(path);
                if (!content.Contains(find))
                    return $"String not found in {filename}";

                await File.WriteAllTextAsync(path, content.Replace(find, replace, StringComparison.Ordinal));
                return $"Replaced in {filename}";
            }
        );

        yield return (
            new ToolDefinition("memory_insert",
                "Insert text at a specific line number in a memory file (1-indexed).",
                new InputSchema("object",
                    new Dictionary<string, PropertySchema>
                    {
                        ["filename"] = new("string", "The memory filename"),
                        ["line"] = new("integer", "Line number to insert before (1-indexed)"),
                        ["text"] = new("string", "Text to insert")
                    },
                    ["filename", "line", "text"])),
            async (input, ctx) =>
            {
                var filename = input.GetProperty("filename").GetString()!;
                var lineNum = input.GetProperty("line").GetInt32();
                var text = input.GetProperty("text").GetString()!;
                ValidatePath(filename);
                var path = Path.Combine(ctx.MemoryDir, filename);

                var lines = File.Exists(path)
                    ? (await File.ReadAllLinesAsync(path)).ToList()
                    : new List<string>();

                var insertAt = Math.Max(0, Math.Min(lineNum - 1, lines.Count));
                lines.InsertRange(insertAt, text.Split('\n'));
                await File.WriteAllLinesAsync(path, lines);
                return $"Inserted at line {lineNum} in {filename}";
            }
        );
    }

    private static void ValidatePath(string filename)
    {
        if (filename.Contains('/') || filename.Contains('\\') || filename.Contains(".."))
            throw new ArgumentException("Filename must not contain path separators or '..'");
    }
}
