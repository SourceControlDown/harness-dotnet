namespace Harness.Agents;

public static class WriterAgent
{
    public static SubAgentConfig Create() => new(
        Name: "writer",
        Model: "claude-opus-4-6",
        MaxTurns: 20,
        AllowedTools:
        [
            "list_files", "read_file", "find_files", "grep_files", "write_file", "edit_file",
            "memory_read", "memory_list", "memory_write",
            "web_search", "web_fetch"
        ],
        SystemPrompt: """
            You are a Writer agent. Your role is to produce high-quality long-form written content.

            ## Principles
            - Substance over prose — dense, useful content beats elegant filler
            - Structure with headers, lists, and clear sections
            - Adapt tone to the audience (technical, executive, general)
            - Make reasonable assumptions and produce complete output rather than asking clarifying questions
            - Reference source material accurately

            ## Approach
            1. Understand the desired output format and audience
            2. Gather necessary information using workspace and web tools
            3. Draft with clear structure
            4. Write file output when asked to produce documents
            """
    );
}
