using Harness;
using Harness.ConsoleUI;
using Spectre.Console;
using System.CommandLine;

// ── CLI setup ──────────────────────────────────────────────────────────────

var agentOpt = new Option<string>("--agent", () => "cofounder", "Which agent to use");
var messageOpt = new Option<string?>("--message", "Send a single message (headless mode)");
var resumeOpt = new Option<string?>("--resume", "Resume a session by ID or name");
var listAgentsOpt = new Option<bool>("--list-agents", "List available agents");
var initOpt = new Option<bool>("--init", "Run first-time setup");

var nameArg = new Argument<string>("name", "Agent name");
var createCmd = new Command("create", "Create a new agent");
createCmd.AddArgument(nameArg);
createCmd.SetHandler(name => AgentCreator.Create(name), nameArg);

var rootCmd = new RootCommand("Harness — Multi-agent AI runtime");
rootCmd.AddOption(agentOpt);
rootCmd.AddOption(messageOpt);
rootCmd.AddOption(resumeOpt);
rootCmd.AddOption(listAgentsOpt);
rootCmd.AddOption(initOpt);
rootCmd.AddCommand(createCmd);

rootCmd.SetHandler(async (agent, message, resume, listAgents, init) =>
{
    // First-run setup
    if (FirstRun.IsFirstRun() || init)
    {
        FirstRun.Run();
        if (init) return;
    }

    // --list-agents
    if (listAgents)
    {
        ListAgents();
        return;
    }

    var config = ConfigLoader.Load();
    var agentName = agent ?? config.DefaultAgent;

    AgentContext ctx;
    try
    {
        ctx = AgentContextResolver.Resolve(agentName);
    }
    catch (InvalidOperationException ex)
    {
        AnsiConsole.MarkupLine($"[red]Error:[/] {ex.Message}");
        Environment.Exit(1);
        return;
    }

    // --message (headless mode)
    if (!string.IsNullOrEmpty(message))
    {
        await RunHeadlessAsync(ctx, config, message);
        return;
    }

    // Interactive console mode
    string? resumeId = resume;
    if (resumeId == null)
    {
        var lastId = await SessionManager.GetLastSessionIdAsync(ctx.SessionsDir);
        // Don't auto-resume — start fresh by default (user must pass --resume explicitly)
        _ = lastId;
    }

    var app = await ConsoleApp.CreateAsync(ctx, config, resumeId);
    await app.RunAsync();

}, agentOpt, messageOpt, resumeOpt, listAgentsOpt, initOpt);

return await rootCmd.InvokeAsync(args);

// ── Helpers ────────────────────────────────────────────────────────────────

static void ListAgents()
{
    var agentsDir = AgentContextResolver.GetAgentsDir();
    if (!Directory.Exists(agentsDir))
    {
        AnsiConsole.MarkupLine("[dim]No agents directory found. Run 'harness --init' first.[/]");
        return;
    }

    var agents = Directory.GetDirectories(agentsDir)
        .Select(d => Path.GetFileName(d))
        .OrderBy(n => n)
        .ToList();

    if (agents.Count == 0)
    {
        AnsiConsole.MarkupLine("[dim]No agents found.[/]");
        return;
    }

    AnsiConsole.MarkupLine("[bold]Available agents:[/]");
    foreach (var name in agents)
        AnsiConsole.MarkupLine($"  [cyan]{name}[/]");
}

static async Task RunHeadlessAsync(AgentContext ctx, HarnessConfig config, string message)
{
    try
    {
        var runner = await AgentBuilder.BuildAsync(ctx, config);
        var result = await runner.RunHeadlessAsync(message);
        Console.WriteLine(result);
    }
    catch (Exception ex)
    {
        AnsiConsole.MarkupLine($"[red]Error:[/] {ex.Message}");
        Environment.Exit(1);
    }
}
