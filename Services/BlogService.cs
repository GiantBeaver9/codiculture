using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Codiculture.Models;

namespace Codiculture.Services;

public sealed class BlogService
{
    private static readonly Regex InlineCodeRegex = new(@"`([^`]+)`", RegexOptions.Compiled);
    private static readonly Regex BoldRegex = new(@"\*\*([^*]+)\*\*", RegexOptions.Compiled);
    private static readonly Regex ItalicRegex = new(@"(?<!\*)\*([^*]+)\*(?!\*)", RegexOptions.Compiled);
    private static readonly Regex LinkRegex = new(@"\[([^\]]+)\]\((https?://[^\s)]+|/[^\s)]*)\)", RegexOptions.Compiled);
    private static readonly Regex SlugCleanRegex = new(@"[^a-z0-9]+", RegexOptions.Compiled);

    private readonly string _seededPostsDir;
    private readonly string _livePostsDir;
    private readonly IConfiguration _configuration;

    public BlogService(IWebHostEnvironment env, IConfiguration configuration)
    {
        _configuration = configuration;
        _seededPostsDir = Path.Combine(env.ContentRootPath, "Content", "Posts");
        _livePostsDir = Path.Combine(env.ContentRootPath, "App_Data", "Posts");
        Directory.CreateDirectory(_seededPostsDir);
        Directory.CreateDirectory(_livePostsDir);
    }

    public bool HasAdminKey() => !string.IsNullOrWhiteSpace(ResolveAdminKey());

    public bool ValidateAdminKey(string? provided)
    {
        var expected = ResolveAdminKey();
        if (string.IsNullOrWhiteSpace(expected) || string.IsNullOrWhiteSpace(provided))
        {
            return false;
        }
        return string.Equals(expected, provided.Trim(), StringComparison.Ordinal);
    }

    private string? ResolveAdminKey()
    {
        var raw = Environment.GetEnvironmentVariable("BLOG_ADMIN_KEY")
            ?? _configuration["BLOG_ADMIN_KEY"]
            ?? _configuration["Blog:AdminKey"];
        return string.IsNullOrWhiteSpace(raw) ? null : raw.Trim().Trim('"', '\'');
    }

    public List<BlogPostSummary> ListPosts()
    {
        return LoadAllPosts()
            .OrderByDescending(p => p.Date, StringComparer.Ordinal)
            .ThenBy(p => p.Title, StringComparer.Ordinal)
            .Select(p => new BlogPostSummary
            {
                Slug = p.Slug,
                Title = p.Title,
                Date = p.Date,
                Author = p.Author,
                Role = p.Role,
                Category = p.Category,
                ReadTime = p.ReadTime,
                Summary = p.Summary
            })
            .ToList();
    }

    public BlogPostDetail? GetPost(string slug)
    {
        if (string.IsNullOrWhiteSpace(slug)) return null;
        var normalized = NormalizeSlug(slug);
        return LoadAllPosts().FirstOrDefault(p =>
            string.Equals(p.Slug, normalized, StringComparison.OrdinalIgnoreCase));
    }

    public BlogPostDetail PublishPost(CreateBlogPostRequest req)
    {
        var title = (req.Title ?? string.Empty).Trim();
        var body = (req.Markdown ?? string.Empty).Replace("\r\n", "\n").Trim();
        var slug = NormalizeSlug(string.IsNullOrWhiteSpace(req.Slug) ? title : req.Slug!);
        if (string.IsNullOrWhiteSpace(slug))
        {
            slug = $"dispatch-{DateTime.UtcNow:yyyyMMdd-HHmmss}";
        }

        var date = DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var author = string.IsNullOrWhiteSpace(req.Author) ? "Jordan Mercer" : req.Author.Trim();
        var role = string.IsNullOrWhiteSpace(req.Role) ? "VP of Developer Velocity & Platform Alignment" : req.Role.Trim();
        var category = string.IsNullOrWhiteSpace(req.Category) ? "Velocity & Culture" : req.Category.Trim();
        var summary = string.IsNullOrWhiteSpace(req.Summary)
            ? ExtractDefaultSummary(body)
            : req.Summary.Trim();
        var readMinutes = Math.Max(2, (int)Math.Ceiling(body.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length / 200.0));
        var readTime = $"{readMinutes} min read";

        var mdFile = new StringBuilder();
        mdFile.AppendLine("---");
        mdFile.AppendLine($"title: {SanitizeHeaderValue(title)}");
        mdFile.AppendLine($"slug: {slug}");
        mdFile.AppendLine($"date: {date}");
        mdFile.AppendLine($"author: {SanitizeHeaderValue(author)}");
        mdFile.AppendLine($"role: {SanitizeHeaderValue(role)}");
        mdFile.AppendLine($"category: {SanitizeHeaderValue(category)}");
        mdFile.AppendLine($"readTime: {readTime}");
        mdFile.AppendLine($"summary: {SanitizeHeaderValue(summary)}");
        mdFile.AppendLine("---");
        mdFile.AppendLine();
        mdFile.AppendLine(body);

        // Save in App_Data/Posts so SmarterASP.NET publishes never wipe live posts
        var targetPath = Path.Combine(_livePostsDir, $"{date}-{slug}.md");
        File.WriteAllText(targetPath, mdFile.ToString(), Encoding.UTF8);

        return ParseMarkdownFile(targetPath)!;
    }

    private static string SanitizeHeaderValue(string input) =>
        input.Replace("\r", " ").Replace("\n", " ").Trim();

    private static string ExtractDefaultSummary(string body)
    {
        foreach (var line in body.Split('\n'))
        {
            var trimmed = line.Trim();
            if (string.IsNullOrWhiteSpace(trimmed) || trimmed.StartsWith('#') || trimmed.StartsWith("```", StringComparison.Ordinal))
            {
                continue;
            }
            return trimmed.Length > 190 ? $"{trimmed[..187]}..." : trimmed;
        }
        return "Official guidance on readable abstractions and modern developer velocity.";
    }

    public static string NormalizeSlug(string raw)
    {
        var lower = raw.Trim().ToLowerInvariant();
        return SlugCleanRegex.Replace(lower, "-").Trim('-');
    }

    private List<BlogPostDetail> LoadAllPosts()
    {
        var bySlug = new Dictionary<string, BlogPostDetail>(StringComparer.OrdinalIgnoreCase);

        foreach (var dir in new[] { _seededPostsDir, _livePostsDir })
        {
            if (!Directory.Exists(dir)) continue;
            foreach (var file in Directory.GetFiles(dir, "*.md").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                var parsed = ParseMarkdownFile(file);
                if (parsed is not null)
                {
                    // Live posts in App_Data/Posts override seeded posts with the same slug
                    bySlug[parsed.Slug] = parsed;
                }
            }
        }

        return bySlug.Values.ToList();
    }

    private static BlogPostDetail? ParseMarkdownFile(string path)
    {
        string raw;
        try
        {
            raw = File.ReadAllText(path, Encoding.UTF8).Replace("\r\n", "\n");
        }
        catch
        {
            return null;
        }

        var meta = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var body = raw;

        if (raw.StartsWith("---\n", StringComparison.Ordinal))
        {
            var endIdx = raw.IndexOf("\n---\n", 4, StringComparison.Ordinal);
            if (endIdx > 4)
            {
                var frontmatter = raw[4..endIdx];
                body = raw[(endIdx + 5)..].Trim();
                foreach (var line in frontmatter.Split('\n'))
                {
                    var colon = line.IndexOf(':');
                    if (colon <= 0) continue;
                    var key = line[..colon].Trim();
                    var val = line[(colon + 1)..].Trim().Trim('"', '\'');
                    meta[key] = val;
                }
            }
        }

        var fileStem = Path.GetFileNameWithoutExtension(path);
        // Strip leading YYYY-MM-DD- if present in filename
        var defaultSlug = Regex.Replace(fileStem, @"^\d{4}-\d{2}-\d{2}-", "");
        var slug = NormalizeSlug(meta.GetValueOrDefault("slug") ?? defaultSlug);
        var title = meta.GetValueOrDefault("title") ?? defaultSlug.Replace('-', ' ');
        var date = meta.GetValueOrDefault("date") ?? File.GetLastWriteTimeUtc(path).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var author = meta.GetValueOrDefault("author") ?? "Jordan Mercer";
        var role = meta.GetValueOrDefault("role") ?? "VP of Developer Velocity";
        var category = meta.GetValueOrDefault("category") ?? "Velocity & Culture";
        var wordCount = Math.Max(1, body.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length);
        var readTime = meta.GetValueOrDefault("readTime") ?? $"{Math.Max(2, (int)Math.Ceiling(wordCount / 200.0))} min read";
        var summary = meta.GetValueOrDefault("summary") ?? ExtractDefaultSummary(body);

        return new BlogPostDetail
        {
            Slug = slug,
            Title = title,
            Date = date,
            Author = author,
            Role = role,
            Category = category,
            ReadTime = readTime,
            Summary = summary,
            MarkdownBody = body,
            HtmlBody = RenderSafeMarkdownHtml(body)
        };
    }

    /// <summary>
    /// Converts Markdown into clean semantic HTML while strictly HTML-encoding all raw text to prevent XSS.
    /// </summary>
    public static string RenderSafeMarkdownHtml(string markdown)
    {
        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        var sb = new StringBuilder();
        var paragraph = new List<string>();
        var inList = false;
        var inCodeBlock = false;
        var codeLang = string.Empty;
        var codeLines = new List<string>();
        var codeBlockCounter = 0;

        void FlushParagraph()
        {
            if (paragraph.Count == 0) return;
            var joined = string.Join(" ", paragraph);
            sb.Append("<p>").Append(FormatInline(joined)).AppendLine("</p>");
            paragraph.Clear();
        }

        void CloseList()
        {
            if (!inList) return;
            sb.AppendLine("</ul>");
            inList = false;
        }

        foreach (var rawLine in lines)
        {
            if (inCodeBlock)
            {
                if (rawLine.TrimStart().StartsWith("```", StringComparison.Ordinal))
                {
                    codeBlockCounter++;
                    var captionId = $"post-code-cap-{codeBlockCounter}";
                    var langLabel = string.IsNullOrWhiteSpace(codeLang) ? "CODE LISTING" : codeLang.ToUpperInvariant();
                    sb.AppendLine("<figure class=\"code-figure\">");
                    sb.Append("  <figcaption class=\"code-caption\" id=\"").Append(captionId).Append("\"><span>")
                      .Append(WebUtility.HtmlEncode(langLabel)).AppendLine("</span></figcaption>");
                    sb.Append("  <pre class=\"code-block\" role=\"region\" aria-labelledby=\"").Append(captionId)
                      .AppendLine("\" tabindex=\"0\"><code>");
                    sb.Append(WebUtility.HtmlEncode(string.Join("\n", codeLines)));
                    sb.AppendLine("</code></pre>");
                    sb.AppendLine("</figure>");

                    inCodeBlock = false;
                    codeLang = string.Empty;
                    codeLines.Clear();
                }
                else
                {
                    codeLines.Add(rawLine);
                }
                continue;
            }

            var trimmed = rawLine.Trim();
            if (trimmed.StartsWith("```", StringComparison.Ordinal))
            {
                FlushParagraph();
                CloseList();
                inCodeBlock = true;
                codeLang = trimmed[3..].Trim();
                continue;
            }

            if (string.IsNullOrWhiteSpace(trimmed))
            {
                FlushParagraph();
                CloseList();
                continue;
            }

            if (trimmed == "---" || trimmed == "***")
            {
                FlushParagraph();
                CloseList();
                sb.AppendLine("<hr>");
                continue;
            }

            if (trimmed.StartsWith("### ", StringComparison.Ordinal))
            {
                FlushParagraph();
                CloseList();
                sb.Append("<h3>").Append(FormatInline(trimmed[4..].Trim())).AppendLine("</h3>");
                continue;
            }

            if (trimmed.StartsWith("## ", StringComparison.Ordinal))
            {
                FlushParagraph();
                CloseList();
                sb.Append("<h2>").Append(FormatInline(trimmed[3..].Trim())).AppendLine("</h2>");
                continue;
            }

            if (trimmed.StartsWith("# ", StringComparison.Ordinal))
            {
                FlushParagraph();
                CloseList();
                sb.Append("<h2>").Append(FormatInline(trimmed[2..].Trim())).AppendLine("</h2>");
                continue;
            }

            if (trimmed.StartsWith("> ", StringComparison.Ordinal))
            {
                FlushParagraph();
                CloseList();
                sb.Append("<blockquote class=\"editorial-quote\"><p>")
                  .Append(FormatInline(trimmed[2..].Trim()))
                  .AppendLine("</p></blockquote>");
                continue;
            }

            if (trimmed.StartsWith("- ", StringComparison.Ordinal) || trimmed.StartsWith("* ", StringComparison.Ordinal))
            {
                FlushParagraph();
                if (!inList)
                {
                    sb.AppendLine("<ul>");
                    inList = true;
                }
                sb.Append("  <li>").Append(FormatInline(trimmed[2..].Trim())).AppendLine("</li>");
                continue;
            }

            CloseList();
            paragraph.Add(trimmed);
        }

        FlushParagraph();
        CloseList();

        if (inCodeBlock && codeLines.Count > 0)
        {
            sb.Append("<pre class=\"code-block\" tabindex=\"0\"><code>")
              .Append(WebUtility.HtmlEncode(string.Join("\n", codeLines)))
              .AppendLine("</code></pre>");
        }

        return sb.ToString();
    }

    private static string FormatInline(string rawText)
    {
        // Escape everything first so raw HTML tags can never execute
        var safe = WebUtility.HtmlEncode(rawText);

        // Extract inline code spans into placeholders so bold/italic regexes don't mangle code
        var codeTokens = new List<string>();
        safe = InlineCodeRegex.Replace(safe, m =>
        {
            var idx = codeTokens.Count;
            codeTokens.Add($"<code>{m.Groups[1].Value}</code>");
            return $"\u0001CODE{idx}\u0001";
        });

        safe = LinkRegex.Replace(safe, "<a href=\"$2\" rel=\"noopener\">$1</a>");
        safe = BoldRegex.Replace(safe, "<strong>$1</strong>");
        safe = ItalicRegex.Replace(safe, "<em>$1</em>");

        for (var i = 0; i < codeTokens.Count; i++)
        {
            safe = safe.Replace($"\u0001CODE{i}\u0001", codeTokens[i], StringComparison.Ordinal);
        }

        return safe;
    }
}
