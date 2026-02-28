namespace Harness;

public static class PromptLoader
{
    public static async Task<string> LoadIdentityAsync(string identityPath) =>
        await File.ReadAllTextAsync(identityPath);
}
