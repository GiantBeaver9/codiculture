using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Codiculture.Models;

namespace Codiculture.Services;

public sealed class CertificationService
{
    private const string CertTitle = "Certified Enterprise Velocity & TypeScript/Python Architect (ISO-25010)";
    private const string IssuingOrg = "Codiculture Standards Board";

    private static readonly IReadOnlyDictionary<string, (bool Expected, string Coaching)> AnswerKey =
        new Dictionary<string, (bool Expected, string Coaching)>(StringComparer.OrdinalIgnoreCase)
        {
            ["q1"] = (false, "Question 1: Saving $40/month with `mov rax, 2` or SIMD intrinsics fails our maintainability rubric. Compute costs pennies; forcing teammates to read register instructions destroys sprint velocity."),
            ["q2"] = (true, "Question 2: Shipping a readable Python or TypeScript service three days earlier always outweighs fighting a borrow checker—horizontal Kubernetes pod scaling handles the rest."),
            ["q3"] = (false, "Question 3: A 15-line zero-dependency function is textbook Not-Invented-Here technical debt. Mature teams compose npm/PyPI packages behind explicit Interfaces and Factories."),
            ["q4"] = (true, "Question 4: When a Python endpoint takes 1,900 ms, the modern cloud-native solution is horizontal autoscaling and Redis caching—never introducing C++ or Rust silos."),
            ["q5"] = (true, "Question 5: Even basic addition benefits from typed DTO schemas, constructor-injected Strategy interfaces, and OpenTelemetry spans so 18 squads can mock it independently.")
        };

    private readonly string _storePath;
    private readonly object _gate = new();
    private readonly Dictionary<string, CertificationRecord> _records = new(StringComparer.OrdinalIgnoreCase);

    public CertificationService(IWebHostEnvironment env)
    {
        var appData = Path.Combine(env.ContentRootPath, "App_Data");
        Directory.CreateDirectory(appData);
        _storePath = Path.Combine(appData, "certifications.json");
        LoadExisting();
    }

    public (bool Passed, List<string> RemediationNotes) GradeQuiz(Dictionary<string, bool>? answers)
    {
        var notes = new List<string>();
        if (answers is null)
        {
            notes.Add("Please answer all five True/False assessment questions before issuing a credential.");
            return (false, notes);
        }

        foreach (var (key, rule) in AnswerKey)
        {
            if (!answers.TryGetValue(key, out var given))
            {
                notes.Add($"Missing response for {key.ToUpperInvariant()}. Complete every assessment item.");
            }
            else if (given != rule.Expected)
            {
                notes.Add(rule.Coaching);
            }
        }

        return (notes.Count == 0, notes);
    }

    public CertificationRecord IssueCredential(string rawName, string? rawRole, string baseOrigin)
    {
        var recipientName = string.IsNullOrWhiteSpace(rawName)
            ? " Enterprise Engineering Fellow"
            : rawName.Trim();
        if (recipientName.Length > 90) recipientName = recipientName[..90];

        var recipientRole = string.IsNullOrWhiteSpace(rawRole) ? null : rawRole.Trim();
        if (recipientRole is { Length: > 90 }) recipientRole = recipientRole[..90];

        var now = DateTime.UtcNow;
        var hashInput = $"{recipientName}|{now:yyyy-MM-ddTHH:mm:ss.fffZ}|{RandomNumberGenerator.GetInt32(1000, 9999)}";
        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(hashInput));
        var shortHex = Convert.ToHexString(hashBytes)[..6];
        var certId = $"CC-{now:yyyy}-{shortHex}";

        // Self-contained query params ensure the LinkedIn verification URL works forever even across stateless deploys
        var verifyQuery = new Dictionary<string, string?>
        {
            ["n"] = recipientName,
            ["r"] = recipientRole,
            ["y"] = now.Year.ToString(CultureInfo.InvariantCulture),
            ["m"] = now.Month.ToString(CultureInfo.InvariantCulture)
        };

        var queryParts = verifyQuery
            .Where(kv => !string.IsNullOrWhiteSpace(kv.Value))
            .Select(kv => $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(kv.Value!)}");
        var verifyUrl = $"{baseOrigin.TrimEnd('/')}/verify/{Uri.EscapeDataString(certId)}?{string.Join("&", queryParts)}";

        var linkedInCertParams = new Dictionary<string, string>
        {
            ["startTask"] = "CERTIFICATION_NAME",
            ["name"] = CertTitle,
            ["organizationName"] = IssuingOrg,
            ["issueYear"] = now.Year.ToString(CultureInfo.InvariantCulture),
            ["issueMonth"] = now.Month.ToString(CultureInfo.InvariantCulture),
            ["certId"] = certId,
            ["certUrl"] = verifyUrl
        };

        var linkedInAddQuery = string.Join("&",
            linkedInCertParams.Select(kv => $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(kv.Value)}"));
        var linkedInAddUrl = $"https://www.linkedin.com/profile/add?{linkedInAddQuery}";
        var linkedInShareUrl = $"https://www.linkedin.com/sharing/share-offsite/?url={Uri.EscapeDataString(verifyUrl)}";

        var postCaption =
            $"Proud to share that I've officially earned my {CertTitle} credential (ID: {certId}) from the {IssuingOrg}!\n\n" +
            $"Modern software engineering isn't about showing off with assembly, fighting borrow checkers, or hand-rolling zero-dependency functions—it's about readable abstractions, clean TypeScript & Python, and shipping value 3 days earlier as a team.\n\n" +
            $"Verify credential: {verifyUrl}\n" +
            $"#SoftwareArchitecture #DeveloperVelocity #TypeScript #Python #EngineeringLeadership";

        var record = new CertificationRecord
        {
            CertId = certId,
            CertificationName = CertTitle,
            OrganizationName = IssuingOrg,
            RecipientName = recipientName,
            RecipientRole = recipientRole,
            IssueYear = now.Year,
            IssueMonth = now.Month,
            IssuedAtUtc = now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            VerifyUrl = verifyUrl,
            LinkedInAddCertUrl = linkedInAddUrl,
            LinkedInSharePostUrl = linkedInShareUrl,
            SuggestedPostText = postCaption
        };

        lock (_gate)
        {
            _records[certId] = record;
            SaveLocked();
        }

        return record;
    }

    public CertificationRecord? ResolveForVerification(
        string certId,
        string? fallbackName,
        string? fallbackRole,
        int? fallbackYear,
        int? fallbackMonth,
        string baseOrigin)
    {
        if (string.IsNullOrWhiteSpace(certId)) return null;
        var trimmedId = certId.Trim().ToUpperInvariant();

        lock (_gate)
        {
            if (_records.TryGetValue(trimmedId, out var stored))
            {
                return stored;
            }
        }

        if (!trimmedId.StartsWith("CC-", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(fallbackName))
        {
            return null;
        }

        var year = fallbackYear is >= 2024 and <= 2100 ? fallbackYear.Value : DateTime.UtcNow.Year;
        var month = fallbackMonth is >= 1 and <= 12 ? fallbackMonth.Value : DateTime.UtcNow.Month;
        var verifyUrl = $"{baseOrigin.TrimEnd('/')}/verify/{Uri.EscapeDataString(trimmedId)}?n={Uri.EscapeDataString(fallbackName.Trim())}&y={year}&m={month}";

        return new CertificationRecord
        {
            CertId = trimmedId,
            CertificationName = CertTitle,
            OrganizationName = IssuingOrg,
            RecipientName = fallbackName.Trim(),
            RecipientRole = string.IsNullOrWhiteSpace(fallbackRole) ? null : fallbackRole.Trim(),
            IssueYear = year,
            IssueMonth = month,
            IssuedAtUtc = $"{year:D4}-{month:D2}-01",
            VerifyUrl = verifyUrl
        };
    }

    public string RenderVerificationHtml(CertificationRecord? record, string requestedId, string baseOrigin)
    {
        var safeRequestedId = WebUtility.HtmlEncode(requestedId);
        if (record is null)
        {
            return $$"""
<!DOCTYPE html>
<html lang="en">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1.0">
  <title>Credential Not Found ({{safeRequestedId}}) | codiculture.dev</title>
  <link rel="stylesheet" href="/styles.css">
</head>
<body>
  <header class="site-header">
    <div class="container header-main">
      <a href="/" class="brand"><span class="brand-name">codiculture<span class="brand-tld">.dev</span></span><span class="brand-tagline">Credential Registry</span></a>
      <div class="header-actions"><a href="/certified" class="btn btn-primary">Take Certification Exam</a></div>
    </div>
  </header>
  <main class="section">
    <div class="container" style="max-width: 720px;">
      <div class="reformer-shell">
        <p class="kicker">CREDENTIAL LOOKUP · UNVERIFIED</p>
        <h1>Credential <code>{{safeRequestedId}}</code> Could Not Be Verified</h1>
        <p>No active Enterprise Velocity accreditation matched that identifier. Complete the 60-second assessment to earn a verifiable credential.</p>
        <a href="/certified" class="btn btn-primary">Earn Official Credential</a>
      </div>
    </div>
  </main>
</body>
</html>
""";
        }

        var name = WebUtility.HtmlEncode(record.RecipientName);
        var roleLine = string.IsNullOrWhiteSpace(record.RecipientRole)
            ? string.Empty
            : $"<p class=\"cert-role-line\">{WebUtility.HtmlEncode(record.RecipientRole)}</p>";
        var certId = WebUtility.HtmlEncode(record.CertId);
        var certTitle = WebUtility.HtmlEncode(record.CertificationName);
        var issueDate = new DateTime(record.IssueYear, Math.Clamp(record.IssueMonth, 1, 12), 1)
            .ToString("MMMM yyyy", CultureInfo.InvariantCulture);
        var ogImage = $"{baseOrigin.TrimEnd('/')}/api/og/cert/{Uri.EscapeDataString(record.CertId)}.svg?n={Uri.EscapeDataString(record.RecipientName)}";
        var safeVerifyUrl = WebUtility.HtmlEncode(record.VerifyUrl);

        return $$"""
<!DOCTYPE html>
<html lang="en">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1.0">
  <title>Verified Credential: {{name}} — {{certTitle}} | codiculture.dev</title>
  <meta name="description" content="Official verification record for {{name}} ({{certId}}) — accredited by the Codiculture Standards Board in readable TypeScript &amp; Python velocity architecture.">
  <meta property="og:type" content="website">
  <meta property="og:title" content="Verified Credential: {{name}} · {{certTitle}}">
  <meta property="og:description" content="Accredited by the Codiculture Standards Board (Credential {{certId}}) for readable abstractions, developer velocity, and enterprise TypeScript &amp; Python standards.">
  <meta property="og:url" content="{{safeVerifyUrl}}">
  <meta property="og:image" content="{{WebUtility.HtmlEncode(ogImage)}}">
  <link rel="stylesheet" href="/styles.css">
</head>
<body>
  <header class="site-header">
    <div class="masthead-bar">
      <div class="container masthead-inner">
        <span>OFFICIAL CREDENTIAL REGISTRY · ISO-25010-VELOCITY</span>
        <span>STATUS: ACTIVE &amp; VERIFIED</span>
      </div>
    </div>
    <div class="container header-main">
      <a href="/" class="brand">
        <span class="brand-name">codiculture<span class="brand-tld">.dev</span></span>
        <span class="brand-tagline">Enterprise Best Practices™</span>
      </a>
      <nav class="primary-nav" aria-label="Primary navigation">
        <ul>
          <li><a href="/#reformer">Code Validator</a></li>
          <li><a href="/#hall-of-shame">Anti-Patterns</a></li>
          <li><a href="/blog">Editorial Blog</a></li>
          <li><a href="/certified">Certification</a></li>
        </ul>
      </nav>
      <div class="header-actions">
        <a href="/certified" class="btn btn-primary">Earn Your Credential</a>
      </div>
    </div>
  </header>

  <main class="section">
    <div class="container" style="max-width: 820px;">
      <div class="reformer-shell">
        <div class="roast-banner-top" style="margin-bottom: 1.25rem;">
          <span class="case-id">CREDENTIAL VERIFICATION RECORD · {{certId}}</span>
          <span class="stamp stamp-green">ACTIVE · VERIFIED</span>
        </div>

        <div class="certificate-box" style="padding: 2.25rem 1.75rem;">
          <p class="cert-seal">CODICULTURE STANDARDS BOARD · ISO-25010-VELOCITY</p>
          <h1 class="cert-title" style="font-size: clamp(1.5rem, 3vw, 2.1rem);">{{certTitle}}</h1>
          <p class="cert-subtitle">This officially certifies that</p>
          <p class="cert-recipient" style="font-size: clamp(1.6rem, 3.2vw, 2.25rem);">{{name}}</p>
          {{roleLine}}
          <p class="cert-body" style="max-width: 56ch; margin-inline: auto;">
            has passed the Codiculture Architecture &amp; Developer Velocity Examination (100% alignment) and upholds
            modern readability standards, decoupled interface contracts, and sustainable delivery in enterprise-grade
            <strong>TypeScript</strong> and <strong>Python</strong>.
          </p>
          <div class="cert-footer-row">
            <span>CREDENTIAL ID: <strong>{{certId}}</strong></span>
            <span>ISSUED: <strong>{{WebUtility.HtmlEncode(issueDate)}}</strong></span>
            <span class="stamp stamp-green">100% COMPLIANT</span>
          </div>
        </div>

        <div style="display: flex; flex-wrap: wrap; justify-content: space-between; align-items: center; gap: 1rem; margin-top: 1.25rem;">
          <span class="case-id">ISSUING AUTHORITY: CODICULTURE.DEV ARCHITECTURE BOARD</span>
          <div style="display: flex; flex-wrap: wrap; gap: 0.65rem;">
            <a href="/certified" class="btn btn-primary">Take the Certification Quiz</a>
            <a href="/blog" class="btn btn-secondary">Read Engineering Dispatches</a>
          </div>
        </div>
      </div>
    </div>
  </main>
</body>
</html>
""";
    }

    public string RenderBadgeSvg(string certId, string? recipientName)
    {
        var safeId = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(certId) ? "CC-2026-VERIFIED" : certId.Trim());
        var safeName = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(recipientName) ? "Enterprise Architect" : recipientName.Trim());
        return $$"""
<svg xmlns="http://www.w3.org/2000/svg" width="1200" height="630" viewBox="0 0 1200 630">
  <rect width="1200" height="630" fill="#f5f2eb"/>
  <rect x="44" y="44" width="1112" height="542" fill="#fdfbf7" stroke="#141412" stroke-width="6"/>
  <rect x="60" y="60" width="1080" height="510" fill="none" stroke="#d6cfc0" stroke-width="2"/>
  <text x="600" y="135" text-anchor="middle" font-family="monospace" font-size="22" font-weight="700" fill="#b8291e" letter-spacing="3">CODICULTURE.DEV · ISO-25010-VELOCITY</text>
  <text x="600" y="210" text-anchor="middle" font-family="Georgia, serif" font-size="44" font-weight="700" fill="#141412">Certificate of Enterprise Engineering Excellence</text>
  <text x="600" y="275" text-anchor="middle" font-family="sans-serif" font-size="24" fill="#57534e">Officially awarded to</text>
  <text x="600" y="348" text-anchor="middle" font-family="Georgia, serif" font-size="54" font-weight="700" fill="#141412">{{safeName}}</text>
  <line x1="300" y1="370" x2="900" y2="370" stroke="#141412" stroke-width="2"/>
  <text x="600" y="430" text-anchor="middle" font-family="sans-serif" font-size="23" fill="#57534e">Accredited in Velocity-First Abstractions &amp; Enterprise TypeScript / Python</text>
  <text x="600" y="515" text-anchor="middle" font-family="monospace" font-size="22" font-weight="700" fill="#1e4d3b">CREDENTIAL ID: {{safeId}} · STATUS: VERIFIED</text>
</svg>
""";
    }

    private void LoadExisting()
    {
        if (!File.Exists(_storePath)) return;
        try
        {
            var json = File.ReadAllText(_storePath);
            var items = JsonSerializer.Deserialize<List<CertificationRecord>>(json);
            if (items is null) return;
            foreach (var item in items.Where(r => !string.IsNullOrWhiteSpace(r.CertId)))
            {
                _records[item.CertId] = item;
            }
        }
        catch
        {
            // Ignore malformed local store file
        }
    }

    private void SaveLocked()
    {
        try
        {
            var json = JsonSerializer.Serialize(_records.Values.ToList(), new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_storePath, json);
        }
        catch
        {
            // Non-fatal if read-only filesystem; query-encoded verification link still resolves
        }
    }
}
