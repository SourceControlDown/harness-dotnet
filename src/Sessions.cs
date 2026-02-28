using System.Text.Json;
using System.Text.RegularExpressions;

namespace Harness;

public record SessionData(
    string Id,
    string Name,
    DateTime Created,
    DateTime LastUsed,
    List<SessionMessage> Messages
);

public record SessionMessage(string Role, string Content, string? AgentName = null);

public static class SessionManager
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    public static async Task<string> SaveSessionAsync(string sessionsDir, string? existingId,
        string? name, List<MessageData> messages)
    {
        var id = existingId ?? GenerateId();
        var metaPath = Path.Combine(sessionsDir, $"{id}.meta.json");
        var dataPath = Path.Combine(sessionsDir, $"{id}.json");

        var existing = File.Exists(metaPath)
            ? JsonSerializer.Deserialize<SessionMeta>(await File.ReadAllTextAsync(metaPath), JsonOpts)
            : null;

        var derivedName = name ?? existing?.Name ?? NameFromMessage(messages.FirstOrDefault(m => m.Role == MessageRole.User)?.Content ?? "");
        var meta = new SessionMeta(id, derivedName, existing?.Created ?? DateTime.UtcNow, DateTime.UtcNow);
        var data = new SessionData(id, derivedName, meta.Created, meta.LastUsed,
            messages.Select(m => new SessionMessage(m.Role.ToString().ToLower(), m.Content, m.AgentName)).ToList());

        await File.WriteAllTextAsync(metaPath, JsonSerializer.Serialize(meta, JsonOpts));
        await File.WriteAllTextAsync(dataPath, JsonSerializer.Serialize(data, JsonOpts));

        // Track last session
        await File.WriteAllTextAsync(Path.Combine(sessionsDir, "last"), id);

        return id;
    }

    public static async Task<SessionData?> LoadSessionAsync(string sessionsDir, string id)
    {
        var dataPath = Path.Combine(sessionsDir, $"{id}.json");
        if (!File.Exists(dataPath)) return null;

        try
        {
            var json = await File.ReadAllTextAsync(dataPath);
            return JsonSerializer.Deserialize<SessionData>(json, JsonOpts);
        }
        catch { return null; }
    }

    public static async Task<List<SessionMeta>> ListSessionsAsync(string sessionsDir)
    {
        var metas = new List<SessionMeta>();
        foreach (var file in Directory.GetFiles(sessionsDir, "*.meta.json").OrderByDescending(File.GetLastWriteTime))
        {
            try
            {
                var json = await File.ReadAllTextAsync(file);
                var meta = JsonSerializer.Deserialize<SessionMeta>(json, JsonOpts);
                if (meta != null) metas.Add(meta);
            }
            catch { }
        }
        return metas;
    }

    public static async Task<string?> GetLastSessionIdAsync(string sessionsDir)
    {
        var lastPath = Path.Combine(sessionsDir, "last");
        return File.Exists(lastPath) ? (await File.ReadAllTextAsync(lastPath)).Trim() : null;
    }

    public static async Task<SessionMeta?> FindByNameAsync(string sessionsDir, string query)
    {
        var sessions = await ListSessionsAsync(sessionsDir);
        query = query.ToLowerInvariant();

        // Exact match
        var exact = sessions.FirstOrDefault(s => s.Name.ToLowerInvariant() == query);
        if (exact != null) return exact;

        // Starts with
        var startsWith = sessions.FirstOrDefault(s => s.Name.ToLowerInvariant().StartsWith(query));
        if (startsWith != null) return startsWith;

        // Contains
        return sessions.FirstOrDefault(s => s.Name.ToLowerInvariant().Contains(query));
    }

    public static async Task RenameSessionAsync(string sessionsDir, string id, string newName)
    {
        var metaPath = Path.Combine(sessionsDir, $"{id}.meta.json");
        var dataPath = Path.Combine(sessionsDir, $"{id}.json");

        if (File.Exists(metaPath))
        {
            var meta = JsonSerializer.Deserialize<SessionMeta>(await File.ReadAllTextAsync(metaPath), JsonOpts);
            if (meta != null)
            {
                var updated = meta with { Name = newName };
                await File.WriteAllTextAsync(metaPath, JsonSerializer.Serialize(updated, JsonOpts));
            }
        }

        if (File.Exists(dataPath))
        {
            var data = JsonSerializer.Deserialize<SessionData>(await File.ReadAllTextAsync(dataPath), JsonOpts);
            if (data != null)
            {
                var updated = data with { Name = newName };
                await File.WriteAllTextAsync(dataPath, JsonSerializer.Serialize(updated, JsonOpts));
            }
        }
    }

    public static string RelativeTime(DateTime dt)
    {
        var diff = DateTime.UtcNow - dt;
        return diff.TotalSeconds switch
        {
            < 60 => "just now",
            < 3600 => $"{(int)diff.TotalMinutes}m ago",
            < 86400 => $"{(int)diff.TotalHours}h ago",
            < 2592000 => $"{(int)diff.TotalDays}d ago",
            < 31536000 => $"{(int)(diff.TotalDays / 30)}mo ago",
            _ => $"{(int)(diff.TotalDays / 365)}y ago"
        };
    }

    private static string GenerateId() => Guid.NewGuid().ToString("N")[..12];

    private static string NameFromMessage(string content)
    {
        // Strip XML tags
        var clean = Regex.Replace(content, "<[^>]+>", "").Trim();
        var firstLine = clean.Split('\n')[0].Trim();
        return firstLine.Length > 60 ? firstLine[..60] + "…" : firstLine;
    }
}
