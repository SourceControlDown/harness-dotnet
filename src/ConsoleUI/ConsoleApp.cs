using Spectre.Console;

namespace Harness.ConsoleUI;

/// <summary>
/// Interactive console loop. Replaces App.tsx / the full Ink UI.
/// Uses Spectre.Console for color/styling, plain Console.ReadLine() for input.
/// </summary>
public sealed class ConsoleApp
{
    private readonly AgentRunner _runner;
    private readonly AgentContext _ctx;
    private readonly string _agentName;
    private readonly List<MessageData> _history = [];
    private string? _sessionId;
    private readonly CancellationTokenSource _cts = new();

    public ConsoleApp(AgentRunner runner, AgentContext ctx)
    {
        _runner = runner;
        _ctx = ctx;
        _agentName = ctx.Name;
    }

    public static async Task<ConsoleApp> CreateAsync(AgentContext ctx, HarnessConfig config,
        string? resumeSessionId = null)
    {
        var runner = await AgentBuilder.BuildAsync(ctx, config);
        var app = new ConsoleApp(runner, ctx);

        if (resumeSessionId != null)
            await app.ResumeSessionAsync(resumeSessionId);

        return app;
    }

    public async Task RunAsync()
    {
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            _cts.Cancel();
        };

        PrintBanner();

        while (!_cts.Token.IsCancellationRequested)
        {
            StreamingRenderer.PrintPrompt();

            string? input;
            try
            {
                input = Console.ReadLine();
            }
            catch (OperationCanceledException)
            {
                break;
            }

            if (input == null) break; // EOF
            input = input.Trim();
            if (string.IsNullOrEmpty(input)) continue;

            if (input.StartsWith('/'))
            {
                await HandleCommandAsync(input);
                continue;
            }

            await ProcessMessageAsync(input);
        }

        Console.WriteLine();
        AnsiConsole.MarkupLine("[dim]Goodbye.[/]");
    }

    private async Task ProcessMessageAsync(string userMessage)
    {
        StreamingRenderer.PrintUser(userMessage);
        StreamingRenderer.PrintAgentHeader(_agentName);

        ThinkingAnimation? thinking = null;

        try
        {
            var response = await _runner.RunAsync(
                _history,
                userMessage,
                onTextDelta: delta =>
                {
                    // Clear thinking animation before first text
                    if (thinking != null)
                    {
                        thinking.Dispose();
                        thinking = null;
                        StreamingRenderer.PrintAgentHeader(_agentName);
                    }
                    StreamingRenderer.WriteTextDelta(delta);
                    return Task.CompletedTask;
                },
                onToolCall: (toolName, toolInput) =>
                {
                    StreamingRenderer.PrintToolCall(toolName, toolInput);
                    return Task.CompletedTask;
                },
                onThinking: _ =>
                {
                    // Start animation on first thinking block if not already running
                    thinking ??= new ThinkingAnimation(_agentName);
                    return Task.CompletedTask;
                },
                ct: _cts.Token
            );

            thinking?.Dispose();
            StreamingRenderer.EndAgentMessage();

            _history.Add(new MessageData(MessageRole.User, userMessage));
            _history.Add(new MessageData(MessageRole.Assistant, response, _agentName));

            _sessionId = await SessionManager.SaveSessionAsync(_ctx.SessionsDir, _sessionId, null, _history);
        }
        catch (OperationCanceledException)
        {
            thinking?.Dispose();
            Console.WriteLine();
            StreamingRenderer.PrintSystem("[Interrupted]");
        }
        catch (Exception ex)
        {
            thinking?.Dispose();
            Console.WriteLine();
            StreamingRenderer.PrintError(ex.Message);
        }
    }

    private async Task HandleCommandAsync(string input)
    {
        var parts = input.Split(' ', 2);
        var cmd = parts[0].ToLowerInvariant();
        var arg = parts.Length > 1 ? parts[1].Trim() : null;

        switch (cmd)
        {
            case "/sessions":
                var sessions = await SessionManager.ListSessionsAsync(_ctx.SessionsDir);
                StreamingRenderer.PrintSessions(sessions);
                break;

            case "/resume":
                if (string.IsNullOrEmpty(arg))
                {
                    StreamingRenderer.PrintError("Usage: /resume <id or name>");
                    break;
                }
                await ResumeSessionAsync(arg);
                break;

            case "/new":
                _history.Clear();
                _sessionId = null;
                StreamingRenderer.PrintSystem("Started new session.");
                break;

            case "/name":
                if (string.IsNullOrEmpty(arg))
                {
                    StreamingRenderer.PrintError("Usage: /name <new name>");
                    break;
                }
                if (_sessionId != null)
                {
                    await SessionManager.RenameSessionAsync(_ctx.SessionsDir, _sessionId, arg);
                    StreamingRenderer.PrintSystem($"Session renamed to: {arg}");
                }
                else
                {
                    StreamingRenderer.PrintSystem("No active session to rename.");
                }
                break;

            case "/help":
                StreamingRenderer.PrintHelp();
                break;

            case "/quit":
            case "/exit":
                _cts.Cancel();
                break;

            default:
                StreamingRenderer.PrintError($"Unknown command: {cmd}. Type /help for commands.");
                break;
        }
    }

    private async Task ResumeSessionAsync(string idOrName)
    {
        // Try direct ID first, then name search
        var data = await SessionManager.LoadSessionAsync(_ctx.SessionsDir, idOrName);
        if (data == null)
        {
            var meta = await SessionManager.FindByNameAsync(_ctx.SessionsDir, idOrName);
            if (meta != null)
                data = await SessionManager.LoadSessionAsync(_ctx.SessionsDir, meta.Id);
        }

        if (data == null)
        {
            StreamingRenderer.PrintError($"Session not found: {idOrName}");
            return;
        }

        _history.Clear();
        _sessionId = data.Id;

        foreach (var m in data.Messages)
        {
            var role = m.Role.ToLower() == "user" ? MessageRole.User : MessageRole.Assistant;
            _history.Add(new MessageData(role, m.Content, m.AgentName));
        }

        StreamingRenderer.PrintSystem($"Resumed session '{data.Name}' ({data.Messages.Count} messages).");
    }

    private void PrintBanner()
    {
        AnsiConsole.MarkupLine($"[bold magenta]Harness[/] [dim]—[/] [cyan]{_agentName}[/]");
        AnsiConsole.MarkupLine("[dim]Type /help for commands, Ctrl+C to exit.[/]");
        AnsiConsole.MarkupLine("");
    }
}
