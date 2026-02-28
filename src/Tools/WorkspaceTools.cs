using System.Text.Json;
using System.Text.RegularExpressions;

namespace Harness.Tools;

public static class WorkspaceTools
{
    public static IEnumerable<(ToolDefinition Def, Func<JsonElement, AgentContext, Task<string>> Handler)> Create()
    {
        yield return (
            new ToolDefinition("list_files",
                "List files and directories in the workspace.",
                new InputSchema("object",
                    new Dictionary<string, PropertySchema>
                    {
                        ["path"] = new("string", "Relative path within workspace (default: root)"),
                        ["filter"] = new("string", "Optional glob pattern to filter results")
                    },
                    [])),
            (input, ctx) =>
            {
                var relPath = GetOptionalString(input, "path") ?? "";
                var filter = GetOptionalString(input, "filter");
                var dir = ResolveSafe(ctx.WorkspaceDir, relPath);

                if (!Directory.Exists(dir))
                    return Task.FromResult($"Directory not found: {relPath}");

                IEnumerable<string> entries = Directory.GetFileSystemEntries(dir, filter ?? "*",
                    SearchOption.TopDirectoryOnly);

                var lines = entries
                    .OrderBy(e => e)
                    .Select(e =>
                    {
                        var name = Path.GetFileName(e);
                        return Directory.Exists(e) ? $"{name}/" : name;
                    })
                    .Take(500)
                    .ToList();

                return Task.FromResult(lines.Count == 0 ? "(empty)" : string.Join("\n", lines));
            }
        );

        yield return (
            new ToolDefinition("read_file",
                "Read the contents of a file in the workspace.",
                new InputSchema("object",
                    new Dictionary<string, PropertySchema>
                    {
                        ["path"] = new("string", "Relative path to the file")
                    },
                    ["path"])),
            async (input, ctx) =>
            {
                var path = ResolveSafe(ctx.WorkspaceDir, input.GetProperty("path").GetString()!);
                if (!File.Exists(path))
                    return "File not found";

                var content = await File.ReadAllTextAsync(path);
                return content.Length > 100_000 ? content[..100_000] + "\n... (truncated)" : content;
            }
        );

        yield return (
            new ToolDefinition("find_files",
                "Find files by name pattern in the workspace.",
                new InputSchema("object",
                    new Dictionary<string, PropertySchema>
                    {
                        ["pattern"] = new("string", "Glob or regex pattern to match file names"),
                        ["type"] = new("string", "Filter by 'file' or 'dir' (optional)")
                    },
                    ["pattern"])),
            (input, ctx) =>
            {
                var pattern = input.GetProperty("pattern").GetString()!;
                var typeFilter = GetOptionalString(input, "type");

                var globPattern = GlobToRegex(pattern);
                var results = new List<string>();

                foreach (var entry in Directory.GetFileSystemEntries(ctx.WorkspaceDir, "*",
                    SearchOption.AllDirectories))
                {
                    var name = Path.GetFileName(entry);
                    var isDir = Directory.Exists(entry);

                    if (typeFilter == "file" && isDir) continue;
                    if (typeFilter == "dir" && !isDir) continue;

                    if (globPattern.IsMatch(name))
                    {
                        var rel = Path.GetRelativePath(ctx.WorkspaceDir, entry);
                        results.Add(isDir ? $"{rel}/" : rel);
                    }

                    if (results.Count >= 200) break;
                }

                return Task.FromResult(results.Count == 0 ? "(no matches)" : string.Join("\n", results));
            }
        );

        yield return (
            new ToolDefinition("grep_files",
                "Search file contents in the workspace using a regex pattern.",
                new InputSchema("object",
                    new Dictionary<string, PropertySchema>
                    {
                        ["pattern"] = new("string", "Regex pattern to search for"),
                        ["path"] = new("string", "Relative path to search in (default: workspace root)"),
                        ["case_sensitive"] = new("boolean", "Whether search is case-sensitive (default: false)"),
                        ["context"] = new("integer", "Lines of context around matches (default: 2)")
                    },
                    ["pattern"])),
            async (input, ctx) =>
            {
                var pattern = input.GetProperty("pattern").GetString()!;
                var relPath = GetOptionalString(input, "path") ?? "";
                var caseSensitive = input.TryGetProperty("case_sensitive", out var cs) && cs.GetBoolean();
                var context = input.TryGetProperty("context", out var ctx2) ? ctx2.GetInt32() : 2;

                var dir = ResolveSafe(ctx.WorkspaceDir, relPath);
                var regexOptions = caseSensitive ? RegexOptions.None : RegexOptions.IgnoreCase;
                var regex = new Regex(pattern, regexOptions);
                var results = new List<string>();

                foreach (var file in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                {
                    if (IsBinary(file)) continue;
                    try
                    {
                        var lines = await File.ReadAllLinesAsync(file);
                        var rel = Path.GetRelativePath(ctx.WorkspaceDir, file);

                        for (int i = 0; i < lines.Length; i++)
                        {
                            if (regex.IsMatch(lines[i]))
                            {
                                var start = Math.Max(0, i - context);
                                var end = Math.Min(lines.Length - 1, i + context);
                                for (int j = start; j <= end; j++)
                                {
                                    var marker = j == i ? ">" : " ";
                                    results.Add($"{rel}:{j + 1}{marker} {lines[j]}");
                                }
                                results.Add("---");
                            }
                        }
                    }
                    catch { }

                    if (results.Count > 500) break;
                }

                return results.Count == 0 ? "(no matches)" : string.Join("\n", results.Take(500));
            }
        );

        yield return (
            new ToolDefinition("write_file",
                "Write or create a file in the workspace.",
                new InputSchema("object",
                    new Dictionary<string, PropertySchema>
                    {
                        ["path"] = new("string", "Relative path to the file"),
                        ["content"] = new("string", "Content to write")
                    },
                    ["path", "content"])),
            async (input, ctx) =>
            {
                var path = ResolveSafe(ctx.WorkspaceDir, input.GetProperty("path").GetString()!);
                var content = input.GetProperty("content").GetString()!;
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                await File.WriteAllTextAsync(path, content);
                return $"Written: {Path.GetRelativePath(ctx.WorkspaceDir, path)}";
            }
        );

        yield return (
            new ToolDefinition("edit_file",
                "Find and replace text within a workspace file.",
                new InputSchema("object",
                    new Dictionary<string, PropertySchema>
                    {
                        ["path"] = new("string", "Relative path to the file"),
                        ["find"] = new("string", "Text to find (must be unique in the file)"),
                        ["replace"] = new("string", "Replacement text")
                    },
                    ["path", "find", "replace"])),
            async (input, ctx) =>
            {
                var path = ResolveSafe(ctx.WorkspaceDir, input.GetProperty("path").GetString()!);
                var find = input.GetProperty("find").GetString()!;
                var replace = input.GetProperty("replace").GetString()!;

                if (!File.Exists(path)) return "File not found";

                var content = await File.ReadAllTextAsync(path);
                var count = Regex.Matches(content, Regex.Escape(find)).Count;

                if (count == 0) return $"String not found in file";
                if (count > 1) return $"Found {count} occurrences — provide more context to make unique";

                await File.WriteAllTextAsync(path, content.Replace(find, replace, StringComparison.Ordinal));
                return "Edit applied";
            }
        );
    }

    private static string ResolveSafe(string workspaceDir, string relPath)
    {
        var full = Path.GetFullPath(Path.Combine(workspaceDir, relPath));
        if (!full.StartsWith(workspaceDir, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Path must be within workspace");
        return full;
    }

    private static string? GetOptionalString(JsonElement el, string key) =>
        el.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static bool IsBinary(string path)
    {
        var ext = Path.GetExtension(path).ToLower();
        return ext is ".exe" or ".dll" or ".bin" or ".png" or ".jpg" or ".gif" or ".pdf" or ".zip";
    }

    private static Regex GlobToRegex(string glob)
    {
        var pattern = "^" + Regex.Escape(glob).Replace(@"\*", ".*").Replace(@"\?", ".") + "$";
        return new Regex(pattern, RegexOptions.IgnoreCase);
    }
}
