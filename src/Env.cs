namespace Harness;

public static class EnvLoader
{
    public static Dictionary<string, string> LoadAgentEnv(string agentDir)
    {
        var envPath = Path.Combine(agentDir, ".env");
        if (!File.Exists(envPath))
            return [];

        try
        {
            return DotNetEnv.Env.Load(envPath, new DotNetEnv.LoadOptions(setEnvVars: false))
                .ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
        }
        catch
        {
            return [];
        }
    }
}
