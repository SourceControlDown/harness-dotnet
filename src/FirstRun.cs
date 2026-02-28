using Spectre.Console;

namespace Harness;

public static class FirstRun
{
    private static readonly string HomeDir = ConfigLoader.GetHomeDir();

    public static bool IsFirstRun() => !Directory.Exists(HomeDir);

    public static void Run()
    {
        Directory.CreateDirectory(HomeDir);
        Directory.CreateDirectory(Path.Combine(HomeDir, "agents"));
        Directory.CreateDirectory(Path.Combine(HomeDir, "state"));

        CopyDefaultAgents();
        ConfigLoader.WriteDefault();
        PrintWelcome();
    }

    private static void CopyDefaultAgents()
    {
        var defaultsDir = GetDefaultsDir();
        if (!Directory.Exists(defaultsDir)) return;

        var agentsDir = AgentContextResolver.GetAgentsDir();

        foreach (var agentDir in Directory.GetDirectories(defaultsDir))
        {
            var agentName = Path.GetFileName(agentDir);
            var destDir = Path.Combine(agentsDir, agentName);
            Directory.CreateDirectory(destDir);
            Directory.CreateDirectory(Path.Combine(destDir, "memory"));

            foreach (var file in Directory.GetFiles(agentDir))
                File.Copy(file, Path.Combine(destDir, Path.GetFileName(file)), overwrite: false);
        }
    }

    private static string GetDefaultsDir()
    {
        // Look relative to assembly location
        var assemblyDir = AppContext.BaseDirectory;
        return Path.Combine(assemblyDir, "defaults", "agents");
    }

    private static void PrintWelcome()
    {
        AnsiConsole.MarkupLine("[bold cyan]Welcome to Harness![/]");
        AnsiConsole.MarkupLine("");
        AnsiConsole.MarkupLine("Multi-agent AI runtime. Three agents are ready:");
        AnsiConsole.MarkupLine("  [cyan]cofounder[/]   — your default strategic partner");
        AnsiConsole.MarkupLine("  [cyan]assistant[/]   — general-purpose helper");
        AnsiConsole.MarkupLine("  [cyan]analyst[/]     — research and analysis");
        AnsiConsole.MarkupLine("");
        AnsiConsole.MarkupLine("[dim]Usage:[/]");
        AnsiConsole.MarkupLine("  [green]harness[/]                    start interactive session");
        AnsiConsole.MarkupLine("  [green]harness --agent analyst[/]    use a specific agent");
        AnsiConsole.MarkupLine("  [green]harness --message \"hello\"[/]  one-shot headless mode");
        AnsiConsole.MarkupLine("  [green]harness create myagent[/]     create a new agent");
        AnsiConsole.MarkupLine("  [green]harness --list-agents[/]      list available agents");
        AnsiConsole.MarkupLine("");
    }
}
