using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace Harness;


public static class ConfigLoader
{
    private static readonly string HomeDir = GetHomeDir();
    private static readonly string ConfigPath = Path.Combine(HomeDir, "config.yaml");

    public static string GetHomeDir() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".mastersof-ai");

    public static HarnessConfig Load()
    {
        if (!File.Exists(ConfigPath))
            return new HarnessConfig();

        try
        {
            var yaml = File.ReadAllText(ConfigPath);
            var deserializer = new DeserializerBuilder()
                .WithNamingConvention(CamelCaseNamingConvention.Instance)
                .IgnoreUnmatchedProperties()
                .Build();

            var raw = deserializer.Deserialize<RawConfig>(yaml) ?? new RawConfig();
            return Merge(raw);
        }
        catch
        {
            return new HarnessConfig();
        }
    }

    public static void WriteDefault()
    {
        var template = """
            # Harness configuration
            model: claude-opus-4-6
            defaultAgent: cofounder
            effort: high
            tools:
              memory: true
              workspace: true
              web: true
              shell: true
              tasks: true
              introspection: true
              models: true
            """;
        File.WriteAllText(ConfigPath, template);
    }

    private static HarnessConfig Merge(RawConfig raw) => new HarnessConfig
    {
        Model = raw.Model ?? "claude-opus-4-6",
        DefaultAgent = raw.DefaultAgent ?? "cofounder",
        Effort = raw.Effort ?? "high",
        Tools = new ToolsConfig
        {
            Memory = raw.Tools?.Memory ?? true,
            Workspace = raw.Tools?.Workspace ?? true,
            Web = raw.Tools?.Web ?? true,
            Shell = raw.Tools?.Shell ?? true,
            Tasks = raw.Tools?.Tasks ?? true,
            Introspection = raw.Tools?.Introspection ?? true,
            Models = raw.Tools?.Models ?? true,
        }
    };

    private sealed class RawConfig
    {
        public string? Model { get; set; }
        public string? DefaultAgent { get; set; }
        public string? Effort { get; set; }
        public RawToolsConfig? Tools { get; set; }
    }

    private sealed class RawToolsConfig
    {
        public bool Memory { get; set; } = true;
        public bool Workspace { get; set; } = true;
        public bool Web { get; set; } = true;
        public bool Shell { get; set; } = true;
        public bool Tasks { get; set; } = true;
        public bool Introspection { get; set; } = true;
        public bool Models { get; set; } = true;
    }
}
