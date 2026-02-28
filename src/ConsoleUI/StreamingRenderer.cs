using Spectre.Console;

namespace Harness.ConsoleUI;

/// <summary>
/// Renders streaming responses and tool activity to the console.
/// Replaces StreamingResponse.tsx from the original Ink implementation.
/// </summary>
public static class StreamingRenderer
{
    /// <summary>Render a user message.</summary>
    public static void PrintUser(string content)
    {
        AnsiConsole.MarkupLine($"[bold cyan]You:[/] {Escape(content)}");
    }

    /// <summary>Print the agent name/header before streaming begins.</summary>
    public static void PrintAgentHeader(string agentName)
    {
        AnsiConsole.Markup($"[bold magenta]{Capitalize(agentName)}:[/] ");
    }

    /// <summary>Write a streaming text delta inline.</summary>
    public static void WriteTextDelta(string delta)
    {
        AnsiConsole.Markup(Escape(delta));
    }

    /// <summary>Finish the streaming line.</summary>
    public static void EndAgentMessage()
    {
        Console.WriteLine();
    }

    /// <summary>Print a tool call notification.</summary>
    public static void PrintToolCall(string toolName, string input)
    {
        AnsiConsole.MarkupLine($"\n  [cyan]→[/] [dim]{toolName}[/]");
    }

    /// <summary>Print a system/info message.</summary>
    public static void PrintSystem(string message)
    {
        AnsiConsole.MarkupLine($"[yellow]{Escape(message)}[/]");
    }

    /// <summary>Print an error message.</summary>
    public static void PrintError(string message)
    {
        AnsiConsole.MarkupLine($"[bold red]Error:[/] {Escape(message)}");
    }

    /// <summary>Print the session list table.</summary>
    public static void PrintSessions(List<SessionMeta> sessions)
    {
        if (sessions.Count == 0)
        {
            AnsiConsole.MarkupLine("[dim]No saved sessions.[/]");
            return;
        }

        var table = new Table();
        table.AddColumn(new TableColumn("[cyan]ID[/]").Width(14));
        table.AddColumn(new TableColumn("[cyan]Name[/]"));
        table.AddColumn(new TableColumn("[cyan]Last Used[/]").Width(12));

        foreach (var s in sessions)
            table.AddRow(s.Id[..Math.Min(12, s.Id.Length)], Escape(s.Name), SessionManager.RelativeTime(s.LastUsed));

        AnsiConsole.Write(table);
    }

    /// <summary>Print a thinking block (dimmed).</summary>
    public static void PrintThinking(string thinking)
    {
        var preview = thinking.Split('\n').TakeLast(3);
        foreach (var line in preview)
            AnsiConsole.MarkupLine($"  [dim italic]{Escape(line)}[/]");
    }

    /// <summary>Print the input prompt.</summary>
    public static void PrintPrompt()
    {
        AnsiConsole.Markup("[bold cyan]You:[/] ");
    }

    /// <summary>Print help/command list.</summary>
    public static void PrintHelp()
    {
        AnsiConsole.MarkupLine("[bold]Commands:[/]");
        AnsiConsole.MarkupLine("  [cyan]/sessions[/]         list saved sessions");
        AnsiConsole.MarkupLine("  [cyan]/resume <id|name>[/]  resume a session");
        AnsiConsole.MarkupLine("  [cyan]/new[/]               start a new session");
        AnsiConsole.MarkupLine("  [cyan]/name <name>[/]       rename current session");
        AnsiConsole.MarkupLine("  [cyan]/quit[/]  or  Ctrl+C  exit");
    }

    private static string Escape(string s) =>
        s.Replace("[", "[[").Replace("]", "]]");

    private static string Capitalize(string s) =>
        string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s[1..];
}
