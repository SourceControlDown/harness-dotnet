namespace Harness;

public static class AgentCreator
{
    public static void Create(string name)
    {
        var agentsDir = AgentContextResolver.GetAgentsDir();
        var agentDir = Path.Combine(agentsDir, name);

        if (Directory.Exists(agentDir))
        {
            Console.Error.WriteLine($"Agent '{name}' already exists at {agentDir}");
            Environment.Exit(1);
        }

        Directory.CreateDirectory(agentDir);
        Directory.CreateDirectory(Path.Combine(agentDir, "memory"));

        var identity = $"""
            # {char.ToUpper(name[0]) + name[1..]}

            You are a helpful AI assistant.

            ## Guidelines

            1. Be clear and concise in your responses.
            2. Use your available tools to complete tasks thoroughly.
            3. Manage your memory to persist important information across sessions.
            """;

        File.WriteAllText(Path.Combine(agentDir, "IDENTITY.md"), identity);
        Console.WriteLine($"Agent '{name}' created at {agentDir}");
        Console.WriteLine($"Edit {Path.Combine(agentDir, "IDENTITY.md")} to customize your agent.");
    }
}
