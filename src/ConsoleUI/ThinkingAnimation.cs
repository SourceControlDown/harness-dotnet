using Spectre.Console;

namespace Harness.ConsoleUI;

/// <summary>
/// Animated "thinking" indicator using Spectre.Console.
/// Replicates the fire-bar animation from ThinkingAnimation.tsx.
/// </summary>
public sealed class ThinkingAnimation : IDisposable
{
    private static readonly string[] FireBlocks = ["▁", "▂", "▃", "▄", "▅", "▆", "▇", "█"];
    private static readonly string[] FireColors =
    [
        "rgb(80,20,0)", "rgb(140,40,0)", "rgb(200,80,0)",
        "rgb(230,120,0)", "rgb(255,160,30)", "rgb(255,200,80)",
        "rgb(255,230,150)", "white"
    ];

    private static readonly string[] Labels = ["thinking", "reasoning", "considering", "reflecting"];

    private readonly string _agentName;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _task;
    private int _labelIndex;
    private int _tick;

    public ThinkingAnimation(string agentName)
    {
        _agentName = agentName;
        _task = RunAsync(_cts.Token);
    }

    private async Task RunAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                Render();
                await Task.Delay(70, ct);
            }
            catch (OperationCanceledException) { break; }
        }
    }

    private void Render()
    {
        var bar = BuildFireBar(20);
        var label = Labels[_labelIndex % Labels.Length];
        var dots = new string('.', (_tick / 3) % 4);
        var line = $" {bar} [dim]{_agentName}[/] [italic dim]{label}{dots}[/]";

        // Advance label every ~240ms (240/70 ≈ 3.4 ticks per label step)
        if (_tick % 4 == 0) _labelIndex++;
        _tick++;

        AnsiConsole.Markup($"\r{line}");
    }

    private static string BuildFireBar(int width)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < width; i++)
        {
            // Three overlapping sine waves for organic flicker
            var t = DateTime.UtcNow.Millisecond / 1000.0;
            var wave1 = Math.Sin(t * 6.28 + i * 0.5);
            var wave2 = Math.Sin(t * 9.42 + i * 0.3);
            var wave3 = Math.Sin(t * 3.14 + i * 0.7);
            var combined = (wave1 + wave2 + wave3) / 3.0;
            var normalized = (combined + 1.0) / 2.0;
            var blockIdx = (int)(normalized * (FireBlocks.Length - 1));
            var colorIdx = (int)(normalized * (FireColors.Length - 1));
            sb.Append($"[{FireColors[colorIdx]}]{FireBlocks[blockIdx]}[/]");
        }
        return sb.ToString();
    }

    public void Dispose()
    {
        _cts.Cancel();
        try { _task.Wait(500); } catch { }
        // Clear the animation line
        var width = 80;
        try { width = Console.WindowWidth; } catch { }
        Console.Write($"\r{new string(' ', width)}\r");
        _cts.Dispose();
    }
}
