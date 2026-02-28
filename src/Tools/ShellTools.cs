using System.Diagnostics;
using System.Text.Json;

namespace Harness.Tools;

public static class ShellTools
{
    public static IEnumerable<(ToolDefinition Def, Func<JsonElement, AgentContext, Task<string>> Handler)> Create()
    {
        yield return (
            new ToolDefinition("shell_exec",
                "Execute a shell command in the workspace directory.",
                new InputSchema("object",
                    new Dictionary<string, PropertySchema>
                    {
                        ["command"] = new("string", "The shell command to execute"),
                        ["cwd"] = new("string", "Working directory (relative to workspace, optional)"),
                        ["timeout"] = new("integer", "Timeout in seconds (default: 30, max: 300)")
                    },
                    ["command"])),
            async (input, ctx) =>
            {
                var command = input.GetProperty("command").GetString()!;
                var cwd = input.TryGetProperty("cwd", out var cwdProp) && cwdProp.ValueKind == JsonValueKind.String
                    ? Path.Combine(ctx.WorkspaceDir, cwdProp.GetString()!)
                    : ctx.WorkspaceDir;
                var timeoutSecs = input.TryGetProperty("timeout", out var to) ? Math.Min(to.GetInt32(), 300) : 30;

                var psi = new ProcessStartInfo
                {
                    FileName = "/bin/sh",
                    Arguments = $"-c {EscapeArg(command)}",
                    WorkingDirectory = cwd,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                };

                using var process = Process.Start(psi)!;
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSecs));

                var stdout = process.StandardOutput.ReadToEndAsync(cts.Token);
                var stderr = process.StandardError.ReadToEndAsync(cts.Token);

                try
                {
                    await process.WaitForExitAsync(cts.Token);
                }
                catch (OperationCanceledException)
                {
                    process.Kill(entireProcessTree: true);
                    return $"Command timed out after {timeoutSecs}s";
                }

                var outText = await stdout;
                var errText = await stderr;
                var combined = (outText + errText).Trim();

                if (string.IsNullOrEmpty(combined))
                    combined = "(no output)";

                var exitCode = process.ExitCode;
                var result = combined.Length > 1_048_576 ? combined[..1_048_576] + "\n... (truncated)" : combined;

                return exitCode == 0 ? result : $"Exit code {exitCode}:\n{result}";
            }
        );
    }

    private static string EscapeArg(string arg) =>
        "'" + arg.Replace("'", "'\\''") + "'";
}
