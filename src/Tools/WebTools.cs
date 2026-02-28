using System.Text.Json;
using System.Text.RegularExpressions;
using HtmlAgilityPack;

namespace Harness.Tools;

public static class WebTools
{
    private static readonly HttpClient Http = new();

    static WebTools()
    {
        Http.DefaultRequestHeaders.UserAgent.ParseAdd("MastersOfAI-Harness/0.1.0");
        Http.Timeout = TimeSpan.FromSeconds(30);
    }

    public static IEnumerable<(ToolDefinition Def, Func<JsonElement, AgentContext, Task<string>> Handler)> Create()
    {
        yield return (
            new ToolDefinition("web_search",
                "Search the web using Brave Search API. Requires BRAVE_API_KEY environment variable.",
                new InputSchema("object",
                    new Dictionary<string, PropertySchema>
                    {
                        ["query"] = new("string", "The search query"),
                        ["count"] = new("integer", "Number of results (default: 5, max: 20)")
                    },
                    ["query"])),
            async (input, _) =>
            {
                var query = input.GetProperty("query").GetString()!;
                var count = input.TryGetProperty("count", out var c) ? Math.Min(c.GetInt32(), 20) : 5;
                var apiKey = Environment.GetEnvironmentVariable("BRAVE_API_KEY");

                if (string.IsNullOrEmpty(apiKey))
                    return "BRAVE_API_KEY is not set. Web search is unavailable.";

                using var req = new HttpRequestMessage(HttpMethod.Get,
                    $"https://api.search.brave.com/res/v1/web/search?q={Uri.EscapeDataString(query)}&count={count}");
                req.Headers.Add("Accept", "application/json");
                req.Headers.Add("Accept-Encoding", "gzip");
                req.Headers.Add("X-Subscription-Token", apiKey);

                using var resp = await Http.SendAsync(req);
                if (!resp.IsSuccessStatusCode)
                    return $"Search failed: HTTP {(int)resp.StatusCode}";

                var json = await resp.Content.ReadAsStringAsync();
                return FormatBraveResults(json);
            }
        );

        yield return (
            new ToolDefinition("web_fetch",
                "Fetch a web page and return its main content as markdown.",
                new InputSchema("object",
                    new Dictionary<string, PropertySchema>
                    {
                        ["url"] = new("string", "The URL to fetch")
                    },
                    ["url"])),
            async (input, _) =>
            {
                var url = input.GetProperty("url").GetString()!;

                try
                {
                    var html = await Http.GetStringAsync(url);
                    var markdown = HtmlToMarkdown(html, url);
                    return markdown.Length > 50_000 ? markdown[..50_000] + "\n... (truncated)" : markdown;
                }
                catch (Exception ex)
                {
                    return $"Failed to fetch {url}: {ex.Message}";
                }
            }
        );
    }

    private static string FormatBraveResults(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var results = new List<string>();

            if (doc.RootElement.TryGetProperty("web", out var web) &&
                web.TryGetProperty("results", out var items))
            {
                foreach (var item in items.EnumerateArray())
                {
                    var title = item.TryGetProperty("title", out var t) ? t.GetString() : "";
                    var url = item.TryGetProperty("url", out var u) ? u.GetString() : "";
                    var desc = item.TryGetProperty("description", out var d) ? d.GetString() : "";
                    results.Add($"**{title}**\n{url}\n{desc}");
                }
            }

            return results.Count == 0 ? "(no results)" : string.Join("\n\n---\n\n", results);
        }
        catch
        {
            return "Failed to parse search results";
        }
    }

    private static string HtmlToMarkdown(string html, string baseUrl)
    {
        var doc = new HtmlDocument();
        doc.LoadHtml(html);

        // Remove scripts, styles, nav, footer
        foreach (var tag in new[] { "script", "style", "nav", "footer", "header", "aside" })
        {
            foreach (var node in doc.DocumentNode.SelectNodes($"//{tag}") ?? [])
                node.Remove();
        }

        // Try to find main content
        var main = doc.DocumentNode.SelectSingleNode("//main")
            ?? doc.DocumentNode.SelectSingleNode("//article")
            ?? doc.DocumentNode.SelectSingleNode("//div[@id='content']")
            ?? doc.DocumentNode.SelectSingleNode("//div[@class='content']")
            ?? doc.DocumentNode.SelectSingleNode("//body")
            ?? doc.DocumentNode;

        var text = ConvertNodeToMarkdown(main);
        return Regex.Replace(text, @"\n{3,}", "\n\n").Trim();
    }

    private static string ConvertNodeToMarkdown(HtmlNode node)
    {
        var sb = new System.Text.StringBuilder();

        foreach (var child in node.ChildNodes)
        {
            if (child.NodeType == HtmlNodeType.Text)
            {
                var text = HtmlEntity.DeEntitize(child.InnerText).Trim();
                if (!string.IsNullOrWhiteSpace(text))
                    sb.Append(text + " ");
            }
            else if (child.NodeType == HtmlNodeType.Element)
            {
                var tag = child.Name.ToLower();
                var inner = ConvertNodeToMarkdown(child);

                sb.Append(tag switch
                {
                    "h1" => $"\n# {inner.Trim()}\n\n",
                    "h2" => $"\n## {inner.Trim()}\n\n",
                    "h3" => $"\n### {inner.Trim()}\n\n",
                    "h4" or "h5" or "h6" => $"\n#### {inner.Trim()}\n\n",
                    "p" => $"\n{inner.Trim()}\n\n",
                    "br" => "\n",
                    "strong" or "b" => $"**{inner.Trim()}**",
                    "em" or "i" => $"*{inner.Trim()}*",
                    "code" => $"`{inner.Trim()}`",
                    "pre" => $"\n```\n{child.InnerText.Trim()}\n```\n\n",
                    "a" => inner,
                    "li" => $"\n- {inner.Trim()}",
                    "ul" or "ol" => $"\n{inner}\n",
                    "blockquote" => $"\n> {inner.Trim()}\n\n",
                    _ => inner
                });
            }
        }

        return sb.ToString();
    }
}
