namespace Harness;

public record AgentContext(
    string Name,
    string AgentDir,
    string IdentityPath,
    string MemoryDir,
    string StateDir,
    string SessionsDir,
    string ProposalsDir,
    string LogsDir,
    string WorkspaceDir
);

public static class AgentContextResolver
{
    private const string DefaultAgent = "cofounder";

    public static string GetAgentsDir() =>
        Path.Combine(ConfigLoader.GetHomeDir(), "agents");

    public static AgentContext Resolve(string? agentName = null)
    {
        agentName ??= DefaultAgent;
        var agentsDir = GetAgentsDir();
        var agentDir = Path.Combine(agentsDir, agentName);
        var identityPath = Path.Combine(agentDir, "IDENTITY.md");

        if (!Directory.Exists(agentDir))
            throw new InvalidOperationException($"Agent '{agentName}' not found. Run 'harness create {agentName}' to create it.");

        if (!File.Exists(identityPath))
            throw new InvalidOperationException($"Agent '{agentName}' is missing IDENTITY.md at {identityPath}.");

        var ctx = new AgentContext(
            Name: agentName,
            AgentDir: agentDir,
            IdentityPath: identityPath,
            MemoryDir: EnsureDir(agentDir, "memory"),
            StateDir: EnsureDir(agentDir, "state"),
            SessionsDir: EnsureDir(agentDir, "sessions"),
            ProposalsDir: EnsureDir(agentDir, "proposals"),
            LogsDir: EnsureDir(agentDir, "logs"),
            WorkspaceDir: EnsureDir(agentDir, "workspace")
        );

        return ctx;
    }

    private static string EnsureDir(string parent, string name)
    {
        var path = Path.Combine(parent, name);
        Directory.CreateDirectory(path);
        return path;
    }
}
