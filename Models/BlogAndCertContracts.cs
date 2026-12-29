using System.Text.Json.Serialization;

namespace Codiculture.Models;

public sealed class CertificationIssueRequest
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("role")]
    public string? Role { get; set; }

    [JsonPropertyName("answers")]
    public Dictionary<string, bool> Answers { get; set; } = new();
}

public sealed class CertificationRecord
{
    [JsonPropertyName("certId")]
    public string CertId { get; set; } = string.Empty;

    [JsonPropertyName("certificationName")]
    public string CertificationName { get; set; } =
        "Certified Enterprise Velocity & TypeScript/Python Architect (ISO-25010)";

    [JsonPropertyName("organizationName")]
    public string OrganizationName { get; set; } = "Codiculture Standards Board";

    [JsonPropertyName("recipientName")]
    public string RecipientName { get; set; } = string.Empty;

    [JsonPropertyName("recipientRole")]
    public string? RecipientRole { get; set; }

    [JsonPropertyName("issueYear")]
    public int IssueYear { get; set; }

    [JsonPropertyName("issueMonth")]
    public int IssueMonth { get; set; }

    [JsonPropertyName("issuedAtUtc")]
    public string IssuedAtUtc { get; set; } = string.Empty;

    [JsonPropertyName("score")]
    public string Score { get; set; } = "5/5 (100% VELOCITY ALIGNED)";

    [JsonPropertyName("verifyUrl")]
    public string VerifyUrl { get; set; } = string.Empty;

    [JsonPropertyName("linkedInAddCertUrl")]
    public string LinkedInAddCertUrl { get; set; } = string.Empty;

    [JsonPropertyName("linkedInSharePostUrl")]
    public string LinkedInSharePostUrl { get; set; } = string.Empty;

    [JsonPropertyName("suggestedPostText")]
    public string SuggestedPostText { get; set; } = string.Empty;
}

public sealed class BlogPostSummary
{
    [JsonPropertyName("slug")]
    public string Slug { get; set; } = string.Empty;

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("date")]
    public string Date { get; set; } = string.Empty;

    [JsonPropertyName("author")]
    public string Author { get; set; } = string.Empty;

    [JsonPropertyName("role")]
    public string Role { get; set; } = string.Empty;

    [JsonPropertyName("category")]
    public string Category { get; set; } = "Velocity & Culture";

    [JsonPropertyName("readTime")]
    public string ReadTime { get; set; } = "4 min read";

    [JsonPropertyName("summary")]
    public string Summary { get; set; } = string.Empty;
}

public sealed class BlogPostDetail
{
    [JsonPropertyName("slug")]
    public string Slug { get; set; } = string.Empty;

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("date")]
    public string Date { get; set; } = string.Empty;

    [JsonPropertyName("author")]
    public string Author { get; set; } = string.Empty;

    [JsonPropertyName("role")]
    public string Role { get; set; } = string.Empty;

    [JsonPropertyName("category")]
    public string Category { get; set; } = "Velocity & Culture";

    [JsonPropertyName("readTime")]
    public string ReadTime { get; set; } = "4 min read";

    [JsonPropertyName("summary")]
    public string Summary { get; set; } = string.Empty;

    [JsonPropertyName("htmlBody")]
    public string HtmlBody { get; set; } = string.Empty;

    [JsonPropertyName("markdownBody")]
    public string MarkdownBody { get; set; } = string.Empty;
}

public sealed class CreateBlogPostRequest
{
    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("slug")]
    public string? Slug { get; set; }

    [JsonPropertyName("author")]
    public string? Author { get; set; }

    [JsonPropertyName("role")]
    public string? Role { get; set; }

    [JsonPropertyName("category")]
    public string? Category { get; set; }

    [JsonPropertyName("summary")]
    public string? Summary { get; set; }

    [JsonPropertyName("markdown")]
    public string Markdown { get; set; } = string.Empty;
}
