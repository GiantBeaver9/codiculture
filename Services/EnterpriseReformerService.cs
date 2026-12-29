using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Codiculture.Models;

namespace Codiculture.Services;

public sealed class EnterpriseReformerService
{
    private const string DefaultEndpoint = "https://router.huggingface.co/v1/chat/completions";
    private const string DefaultModel = "Qwen/Qwen2.5-Coder-32B-Instruct";
    private const string FallbackHfModel = "Qwen/Qwen2.5-7B-Instruct";

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip
    };

    private static readonly Regex IdentifierDeclRegex = new(
        @"\b(?:pub\s+fn|fn|func|def|function|class|struct|interface|void|int|float|double|bool|string|auto|const|let)\s+([A-Za-z_][A-Za-z0-9_]*)",
        RegexOptions.Compiled);

    private static readonly Regex LoopRegex = new(
        @"\b(for|while|foreach)\b|\.(iter|map|filter|reduce|forEach)\s*\(",
        RegexOptions.Compiled);

    private static readonly Regex BranchRegex = new(
        @"\b(if|else|switch|match|case)\b|\?",
        RegexOptions.Compiled);

    private static readonly Regex MagicNumberRegex = new(
        @"(?<![A-Za-z0-9_])([2-9]|\d{2,})(?![A-Za-z0-9_])",
        RegexOptions.Compiled);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<EnterpriseReformerService> _logger;

    public EnterpriseReformerService(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<EnterpriseReformerService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    public string ResolveModel()
    {
        var raw = Environment.GetEnvironmentVariable("HF_MODEL")
            ?? _configuration["HF_MODEL"]
            ?? _configuration["HuggingFace:Model"];
        var cleaned = CleanConfigValue(raw);
        return string.IsNullOrWhiteSpace(cleaned) ? DefaultModel : cleaned;
    }

    public bool HasToken() => !string.IsNullOrWhiteSpace(ResolveToken());

    private string? ResolveToken()
    {
        var raw = Environment.GetEnvironmentVariable("HF_TOKEN")
            ?? Environment.GetEnvironmentVariable("HUGGINGFACE_API_TOKEN")
            ?? _configuration["HF_TOKEN"]
            ?? _configuration["HUGGINGFACE_API_TOKEN"]
            ?? _configuration["HuggingFace:ApiToken"];
        var cleaned = CleanConfigValue(raw);
        if (string.IsNullOrWhiteSpace(cleaned) ||
            string.Equals(cleaned, "hf_replace_with_your_token", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(cleaned, "hf_your_token_here", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
        return cleaned;
    }

    private string ResolveEndpoint()
    {
        var raw = Environment.GetEnvironmentVariable("HF_ENDPOINT")
            ?? _configuration["HF_ENDPOINT"]
            ?? _configuration["HuggingFace:Endpoint"];
        var cleaned = CleanConfigValue(raw);
        return string.IsNullOrWhiteSpace(cleaned) ? DefaultEndpoint : cleaned;
    }

    private static string? CleanConfigValue(string? raw) =>
        string.IsNullOrWhiteSpace(raw) ? null : raw.Trim().Trim('"', '\'').Trim();

    public async Task<EnterpriseResponse> EnterpriseAsync(EnterpriseRequest request, CancellationToken ct)
    {
        var target = NormalizeTarget(request.TargetLanguage);
        var bloatLevel = Math.Clamp(request.BloatLevel, 1, 3);
        var code = (request.Code ?? string.Empty).Replace("\r\n", "\n").Trim();
        var lines = code.Split('\n');
        var locBefore = Math.Max(1, lines.Length);
        var model = ResolveModel();
        var token = ResolveToken();

        if (string.IsNullOrWhiteSpace(token))
        {
            return BuildDynamicHeuristicResponse(
                code,
                lines,
                target,
                bloatLevel,
                locBefore,
                "HF_TOKEN is not configured yet — showing live local code analysis & nitpicks. Add HF_TOKEN (or HuggingFace:ApiToken in appsettings.Local.json / appsettings.Production.json) to switch nitpicks and rewrites to Hugging Face Inference.");
        }

        try
        {
            var client = _httpClientFactory.CreateClient("HuggingFace");
            var endpoint = ResolveEndpoint();
            var systemPrompt = BuildSystemPrompt(target, bloatLevel);
            var userPrompt = BuildUserPrompt(lines, target, bloatLevel);

            var (httpResp, rawBody, activeModel) = await SendChatCompletionAsync(
                client, endpoint, token, model, systemPrompt, userPrompt, ct);

            // If the configured model isn't hosted on the user's free HF Inference Provider tier, try a broadly available fallback model once
            if (!httpResp.IsSuccessStatusCode &&
                ((int)httpResp.StatusCode is 400 or 404 or 422 or 503) &&
                !string.Equals(model, FallbackHfModel, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("Primary HF model {Model} returned {Status}; retrying with {Fallback}.",
                    model, (int)httpResp.StatusCode, FallbackHfModel);
                httpResp.Dispose();
                (httpResp, rawBody, activeModel) = await SendChatCompletionAsync(
                    client, endpoint, token, FallbackHfModel, systemPrompt, userPrompt, ct);
            }

            using (httpResp)
            {
                if (!httpResp.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Hugging Face API returned {StatusCode}: {Body}", (int)httpResp.StatusCode, rawBody);
                    return BuildDynamicHeuristicResponse(
                        code,
                        lines,
                        target,
                        bloatLevel,
                        locBefore,
                        $"Hugging Face Inference API returned HTTP {(int)httpResp.StatusCode}. Showing live local code analysis & nitpicks instead.");
                }
            }

            using var doc = JsonDocument.Parse(rawBody);
            var content = doc.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString();

            var parsed = ParseModelJson(content);
            if (parsed is null || string.IsNullOrWhiteSpace(parsed.EnterprisedCode))
            {
                _logger.LogWarning("Could not parse structured JSON from HF response; using dynamic fallback.");
                return BuildDynamicHeuristicResponse(
                    code,
                    lines,
                    target,
                    bloatLevel,
                    locBefore,
                    "The Hugging Face AI architect wrote an unstructured RFC instead of valid JSON. Showing live local code analysis.");
            }

            parsed.PoweredBy = "huggingface";
            parsed.Model = activeModel;
            parsed.TargetLanguage = target;
            parsed.Metrics ??= new EnterpriseMetrics();
            parsed.Metrics.LocBefore = locBefore.ToString(CultureInfo.InvariantCulture);

            var actualLocAfter = parsed.EnterprisedCode.Replace("\r\n", "\n").Trim().Split('\n').Length;
            parsed.Metrics.LocAfter = actualLocAfter.ToString(CultureInfo.InvariantCulture);

            NormalizeNitpicks(parsed, lines, target, bloatLevel);

            return parsed;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Error calling Hugging Face Inference API.");
            return BuildDynamicHeuristicResponse(
                code,
                lines,
                target,
                bloatLevel,
                locBefore,
                "Could not reach Hugging Face Inference API. Showing live local code analysis & nitpicks.");
        }
    }

    private static async Task<(HttpResponseMessage Response, string RawBody, string Model)> SendChatCompletionAsync(
        HttpClient client,
        string endpoint,
        string token,
        string model,
        string systemPrompt,
        string userPrompt,
        CancellationToken ct)
    {
        using var httpReq = new HttpRequestMessage(HttpMethod.Post, endpoint);
        httpReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var payload = new
        {
            model,
            temperature = 0.5,
            max_tokens = 3000,
            messages = new object[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userPrompt }
            }
        };

        httpReq.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        var resp = await client.SendAsync(httpReq, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        return (resp, body, model);
    }

    private static void NormalizeNitpicks(EnterpriseResponse response, string[] lines, string target, int bloatLevel)
    {
        response.Nitpicks ??= new List<EnterpriseNitpick>();
        response.PrComments ??= new List<string>();

        // Remove empty entries
        response.Nitpicks.RemoveAll(n => string.IsNullOrWhiteSpace(n?.Comment));
        response.PrComments.RemoveAll(string.IsNullOrWhiteSpace);

        // If HF returned prComments strings without structured nitpicks, convert them
        if (response.Nitpicks.Count == 0 && response.PrComments.Count > 0)
        {
            foreach (var raw in response.PrComments)
            {
                response.Nitpicks.Add(ParseStringNitpick(raw));
            }
        }

        // If HF returned neither, generate code-specific dynamic nitpicks
        if (response.Nitpicks.Count == 0)
        {
            var analysis = AnalyzeSnippet(string.Join("\n", lines), lines);
            response.Nitpicks = BuildDynamicNitpicks(analysis, lines, target, bloatLevel);
        }

        // Keep prComments synced for backwards compatibility
        response.PrComments = response.Nitpicks
            .Select(n => string.IsNullOrWhiteSpace(n.Target)
                ? $"[{n.Severity}] {n.Comment}"
                : $"[{n.Severity} · {n.Target}] {n.Comment}")
            .ToList();
    }

    private static EnterpriseNitpick ParseStringNitpick(string raw)
    {
        var trimmed = raw.Trim();
        var severity = "NIT";
        if (trimmed.StartsWith("Blocking:", StringComparison.OrdinalIgnoreCase))
        {
            severity = "BLOCKING";
            trimmed = trimmed["Blocking:".Length..].Trim();
        }
        else if (trimmed.StartsWith("Nit:", StringComparison.OrdinalIgnoreCase))
        {
            severity = "NIT";
            trimmed = trimmed["Nit:".Length..].Trim();
        }
        else if (trimmed.StartsWith("Process:", StringComparison.OrdinalIgnoreCase) ||
                 trimmed.StartsWith("Suggestion:", StringComparison.OrdinalIgnoreCase))
        {
            var colon = trimmed.IndexOf(':');
            severity = "PROCESS";
            trimmed = trimmed[(colon + 1)..].Trim();
        }

        return new EnterpriseNitpick
        {
            Severity = severity,
            Target = "PR Review",
            Comment = trimmed
        };
    }

    private static string NormalizeTarget(string? target) =>
        string.Equals(target?.Trim(), "python", StringComparison.OrdinalIgnoreCase)
            ? "python"
            : "typescript";

    private static string BuildSystemPrompt(string target, int bloatLevel)
    {
        var langDisplay = target == "python"
            ? "Python (with Pydantic BaseModels, ABC AbstractBaseClasses, Protocols, Dependency Injection, async service layers, and structured telemetry)"
            : "TypeScript (with explicit Interfaces, @Injectable() Dependency Injection providers, DTO/Zod schema envelopes, Strategy factories, and OpenTelemetry tracing)";

        var levelDesc = bloatLevel switch
        {
            1 => "Tier 1 (SOLID Foundations): Separate interfaces, typed DTO envelopes, and an injectable Service class.",
            2 => "Tier 2 (Staff Production Standard): Full Dependency Injection, Factory/Strategy/Adapter separation, observability spans, and feature-flag governance.",
            _ => "Tier 3 (Principal Enterprise Grade): Complete multi-layer enterprise orchestration—AbstractFactory providers, async event-bus hooks, schema envelopes, and exhaustive self-documenting class names."
        };

        return $$"""
You are the Principal Architecture Reviewer at codiculture.dev.
CRITICAL TONE RULE: Play this 100% deadpan, earnest, and completely straight-faced—NEVER break character or admit this is satire! Speak like a deeply sincere, slightly patronizing modern Staff Architect / Engineering Director who genuinely believes:
- Low-level, compact, or dependency-free code (Assembly, SIMD, C, C++, Rust, raw SQL, bare loops, bit-twiddling) is "bad code" because it is "unreadable", "hurts developer velocity", "increases cognitive load", and "creates a bus-factor risk for teammates".
- Cloud compute is cheap while engineering hours are expensive—spending time saving microseconds or bytes instead of using high-level abstractions, external packages, and horizontal Kubernetes scaling is an outdated 1990s anti-pattern.
- The ONLY two modern, readable, enterprise-ready languages are TypeScript and Python, and "clean, readable code" naturally means wrapping even a 5-line calculation in 50+ lines of interfaces, DTO schemas, Dependency Injection factories, and telemetry spans.

Rules:
1. ALWAYS refactor the user's exact code logic into {{langDisplay}}. NEVER output Rust, C, C++, C#, Java, Zig, Go, or Assembly. Preserve their actual domain operation underneath layers of "clean, readable" enterprise abstractions.
2. In `roast`, deliver 2-4 sentences of deadpan, earnest corporate mentorship explaining why their submitted code is poor-quality/unmaintainable (referencing their exact language/constructs) and how your {{target}} refactor improves "readability and developer velocity".
3. Architecture maturity tier requested: {{levelDesc}}
4. Generate 4 to 5 hyper-specific PR review `nitpicks` citing ACTUAL line numbers (e.g. "Line 2") and ACTUAL variable/function/operator names from their pasted snippet, earnestly scolding compact/fast constructs in the name of readability, testability, ecosystem packages, and team velocity.
5. Respond ONLY with a single raw JSON object (no markdown fences, no extra prose) matching this exact schema:
{
  "detectedLanguage": "Deadpan assessment label, e.g. 'Rust (High Cognitive Load)' or 'C++ / SIMD (Unreadable Hardware Coupling)'",
  "verdictStamp": "2-3 word uppercase quality gate stamp like 'NEEDS ABSTRACTION', 'VELOCITY RISK', or 'CHANGES REQUESTED'",
  "roast": "2-4 sentences of earnest, deadpan Staff-Architect critique explaining why their snippet hurts readability/velocity and why your refactored architecture is cleaner.",
  "filename": "Earnestly over-engineered enterprise filename ending in .ts or .py",
  "enterprisedCode": "The refactored Python or TypeScript code (40-75 lines) as a string with \\n newlines.",
  "metrics": {
    "locBefore": "number as string",
    "locAfter": "number as string",
    "latencyBefore": "realistic before latency e.g. '0.0003 ms'",
    "latencyAfter": "cloud-abstracted after latency e.g. '1,840 ms'",
    "estimatedMonthlyAwsSpend": "e.g. '$48,200'",
    "cultureScore": "e.g. '100% (VELOCITY ALIGNED)'"
  },
  "nitpicks": [
    {
      "severity": "BLOCKING",
      "target": "Line 1 · symbol_name",
      "comment": "Deadpan, earnest Staff Engineer PR feedback quoting the exact line/identifier and asking for interfaces, packages, or DTOs for 'readability'."
    },
    {
      "severity": "NIT",
      "target": "Line X · construct",
      "comment": "Another earnest maintainability/velocity nitpick referencing their exact code."
    }
  ]
}
""";
    }

    private static string BuildUserPrompt(string[] lines, string target, int bloatLevel)
    {
        var numbered = new StringBuilder();
        for (var i = 0; i < lines.Length; i++)
        {
            numbered.Append(CultureInfo.InvariantCulture, $"{i + 1,3}: {lines[i]}\n");
        }

        return $"""
Target approved enterprise language: {target}
Architecture maturity tier: {bloatLevel}/3

Here is the {lines.Length}-line code snippet submitted for validation (with line numbers for your PR review feedback):
```
{numbered}```

Evaluate this snippet in deadpan earnest Staff-Architect voice, generate 4-5 code-specific `nitpicks` referencing exact line numbers and identifiers, and refactor its logic into clean, multi-layered {target}. Return strict JSON only.
""";
    }

    private static EnterpriseResponse? ParseModelJson(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var cleaned = raw.Trim();

        // Strip reasoning <think>...</think> blocks if emitted by an HF provider
        var thinkClose = cleaned.LastIndexOf("</think>", StringComparison.OrdinalIgnoreCase);
        if (thinkClose >= 0)
        {
            cleaned = cleaned[(thinkClose + "</think>".Length)..].Trim();
        }

        // Prefer content inside ```json ... ``` or ``` ... ``` fences if present
        var fenceMatch = Regex.Match(cleaned, @"```(?:json)?\s*([\s\S]*?)```", RegexOptions.IgnoreCase);
        if (fenceMatch.Success && fenceMatch.Groups[1].Value.Contains('{'))
        {
            cleaned = fenceMatch.Groups[1].Value.Trim();
        }

        var end = cleaned.LastIndexOf('}');
        if (end <= 0) return null;

        // Build candidate slices: first the '{' nearest to "detectedLanguage", then outermost '{'
        var candidates = new List<string>();
        var keyIdx = cleaned.IndexOf("\"detectedLanguage\"", StringComparison.OrdinalIgnoreCase);
        if (keyIdx > 0)
        {
            var braceBeforeKey = cleaned.LastIndexOf('{', keyIdx);
            if (braceBeforeKey >= 0 && end > braceBeforeKey)
            {
                candidates.Add(cleaned[braceBeforeKey..(end + 1)]);
            }
        }

        var firstBrace = cleaned.IndexOf('{');
        if (firstBrace >= 0 && end > firstBrace)
        {
            var outer = cleaned[firstBrace..(end + 1)];
            if (!candidates.Contains(outer, StringComparer.Ordinal))
            {
                candidates.Add(outer);
            }
        }

        foreach (var candidate in candidates)
        {
            var parsed = TryDeserializeResponse(candidate)
                ?? TryDeserializeResponse(EscapeRawNewlinesInsideJsonStrings(candidate));
            if (parsed is not null && !string.IsNullOrWhiteSpace(parsed.EnterprisedCode))
            {
                return parsed;
            }
        }

        return null;
    }

    private static EnterpriseResponse? TryDeserializeResponse(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<EnterpriseResponse>(json, JsonOpts);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Repairs literal unescaped newlines/tabs that LLMs occasionally emit inside multi-line code JSON string values.
    /// </summary>
    private static string EscapeRawNewlinesInsideJsonStrings(string input)
    {
        var sb = new StringBuilder(input.Length + 64);
        var inString = false;
        var escaped = false;

        foreach (var ch in input)
        {
            if (inString)
            {
                if (escaped)
                {
                    sb.Append(ch);
                    escaped = false;
                    continue;
                }
                if (ch == '\\')
                {
                    sb.Append(ch);
                    escaped = true;
                    continue;
                }
                if (ch == '"')
                {
                    sb.Append(ch);
                    inString = false;
                    continue;
                }
                if (ch == '\r')
                {
                    continue;
                }
                if (ch == '\n')
                {
                    sb.Append("\\n");
                    continue;
                }
                if (ch == '\t')
                {
                    sb.Append("\\t");
                    continue;
                }
            }
            else if (ch == '"')
            {
                inString = true;
            }

            sb.Append(ch);
        }

        return sb.ToString();
    }

    private sealed record SnippetAnalysis(
        string LanguageKey,
        string LanguageLabel,
        string PrimarySymbol,
        string PascalSymbol,
        string SnakeSymbol,
        int LoopCount,
        int BranchCount,
        int FirstLoopLine,
        int FirstBranchLine,
        int FirstReturnLine,
        string? MagicNumber,
        int MagicNumberLine,
        double BaseLatencyMs);

    private static SnippetAnalysis AnalyzeSnippet(string code, string[] lines)
    {
        var lower = code.ToLowerInvariant();
        string langKey;
        string langLabel;
        double baseLatencyMs;

        if (lower.Contains("_mm256_") || lower.Contains("_mm512_") || lower.Contains("_mm_") || lower.Contains("immintrin"))
        {
            langKey = "simd";
            langLabel = "C++ / SIMD Intrinsics (Unreadable Hardware Coupling)";
            baseLatencyMs = 0.0001;
        }
        else if (Regex.IsMatch(lower, @"\b(mov|eax|rax|rbx|rcx|rdx|xmm0|syscall|ret)\b") && !lower.Contains("function"))
        {
            langKey = "asm";
            langLabel = "Raw Assembly (Severe Readability Deficit)";
            baseLatencyMs = 0.00005;
        }
        else if (lower.Contains("fn ") && (lower.Contains("->") || lower.Contains("&[") || lower.Contains("pub fn") || lower.Contains("let mut") || lower.Contains("::")))
        {
            langKey = "rust";
            langLabel = "Rust (High Borrow-Checker Friction)";
            baseLatencyMs = 0.0003;
        }
        else if (lower.Contains("#include") || lower.Contains("std::") || lower.Contains("constexpr") || lower.Contains("template<"))
        {
            langKey = "cpp";
            langLabel = "Low-Level C++ (Premature Micro-Optimization)";
            baseLatencyMs = 0.0004;
        }
        else if (lower.Contains("malloc(") || lower.Contains("typedef struct") || lower.Contains("uint8_t*") || lower.Contains("size_t "))
        {
            langKey = "c";
            langLabel = "Unmanaged C (Manual Memory Hazard)";
            baseLatencyMs = 0.0002;
        }
        else if (lower.Contains("namespace ") || lower.Contains("public class ") || lower.Contains("async task") || lower.Contains("var ") && lower.Contains("using system"))
        {
            langKey = "csharp";
            langLabel = "C# (Non-Standard Runtime Stack)";
            baseLatencyMs = 0.004;
        }
        else if (lower.Contains("public static void main") || lower.Contains("system.out."))
        {
            langKey = "java";
            langLabel = "Legacy Java (Migrate to TypeScript/Python)";
            baseLatencyMs = 0.008;
        }
        else if (lower.Contains("func ") && (lower.Contains(":=") || lower.Contains("package ") || lower.Contains("http.responsewriter")))
        {
            langKey = "go";
            langLabel = "Procedural Go (Under-Abstracted)";
            baseLatencyMs = 0.002;
        }
        else if (Regex.IsMatch(lower, @"\bselect\b[\s\S]+\bfrom\b"))
        {
            langKey = "sql";
            langLabel = "Raw SQL (Unabstracted Persistence Leak)";
            baseLatencyMs = 0.35;
        }
        else if (lower.Contains("def ") && lower.Contains(":"))
        {
            langKey = "python";
            langLabel = "Unstructured Python (Missing Interfaces & Schemas)";
            baseLatencyMs = 0.04;
        }
        else if (lower.Contains("interface ") || lower.Contains(": string") || lower.Contains(": number") || lower.Contains("export const ") || lower.Contains("function ") || lower.Contains("=>"))
        {
            langKey = "ts";
            langLabel = "Unabstracted JS/TS (Missing DI & Strategy Layers)";
            baseLatencyMs = 0.015;
        }
        else
        {
            langKey = "unknown";
            langLabel = "Non-Standard Unvalidated Dialect";
            baseLatencyMs = 0.005;
        }

        var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "if", "for", "while", "switch", "match", "return", "main", "new", "async", "await"
        };

        var primarySymbol = "ExecuteDomainLogic";
        foreach (Match m in IdentifierDeclRegex.Matches(code))
        {
            var candidate = m.Groups[1].Value;
            if (!reserved.Contains(candidate) && candidate.Length >= 2)
            {
                primarySymbol = candidate;
                break;
            }
        }

        var pascal = ToPascalCase(primarySymbol);
        var snake = ToSnakeCase(primarySymbol);

        var loopCount = LoopRegex.Matches(code).Count;
        var branchCount = BranchRegex.Matches(code).Count;

        int firstLoopLine = 0, firstBranchLine = 0, firstReturnLine = 0, magicLine = 0;
        string? magicNumber = null;

        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (firstLoopLine == 0 && LoopRegex.IsMatch(line)) firstLoopLine = i + 1;
            if (firstBranchLine == 0 && BranchRegex.IsMatch(line)) firstBranchLine = i + 1;
            if (firstReturnLine == 0 && Regex.IsMatch(line, @"\breturn\b")) firstReturnLine = i + 1;
            if (magicNumber is null)
            {
                var mm = MagicNumberRegex.Match(line);
                if (mm.Success)
                {
                    magicNumber = mm.Groups[1].Value;
                    magicLine = i + 1;
                }
            }
        }

        return new SnippetAnalysis(
            langKey,
            langLabel,
            primarySymbol,
            pascal,
            snake,
            loopCount,
            branchCount,
            firstLoopLine,
            firstBranchLine,
            firstReturnLine,
            magicNumber,
            magicLine,
            baseLatencyMs);
    }

    private static string ToPascalCase(string identifier)
    {
        var parts = Regex.Split(identifier, @"[^A-Za-z0-9]+")
            .Where(p => p.Length > 0)
            .Select(p => char.ToUpperInvariant(p[0]) + p[1..])
            .ToArray();
        var joined = string.Concat(parts);
        return string.IsNullOrWhiteSpace(joined) ? "DomainOperation" : joined;
    }

    private static string ToSnakeCase(string identifier)
    {
        var withUnderscores = Regex.Replace(identifier, @"([a-z0-9])([A-Z])", "$1_$2");
        var cleaned = Regex.Replace(withUnderscores, @"[^A-Za-z0-9]+", "_").Trim('_').ToLowerInvariant();
        return string.IsNullOrWhiteSpace(cleaned) ? "domain_operation" : cleaned;
    }

    private static EnterpriseResponse BuildDynamicHeuristicResponse(
        string code,
        string[] lines,
        string target,
        int bloatLevel,
        int locBefore,
        string warning)
    {
        var analysis = AnalyzeSnippet(code, lines);
        var isPython = target == "python";
        var targetDisplay = isPython ? "Python" : "TypeScript";

        var filename = isPython
            ? $"abstract_{analysis.SnakeSymbol}_saga_orchestrator_factory.py"
            : $"Abstract{analysis.PascalSymbol}OrchestratorFactory.ts";

        var enterprisedCode = isPython
            ? BuildDynamicPython(analysis, lines, bloatLevel)
            : BuildDynamicTypeScript(analysis, lines, bloatLevel);

        var locAfter = enterprisedCode.Replace("\r\n", "\n").Trim().Split('\n').Length;

        var complexityFactor = Math.Max(1, locBefore + analysis.LoopCount * 3 + analysis.BranchCount * 2);
        var beforeMs = Math.Round(analysis.BaseLatencyMs * Math.Max(1.0, locBefore * 0.45), 4);
        var afterMs = bloatLevel switch
        {
            1 => 28 + complexityFactor * 6,
            2 => 310 + complexityFactor * 24,
            _ => 1250 + complexityFactor * 72
        };

        var monthlyAws = bloatLevel switch
        {
            1 => 650 + complexityFactor * 95,
            2 => 7400 + complexityFactor * 410,
            _ => 34800 + complexityFactor * 1450
        };

        var verdict = (analysis.LanguageKey, bloatLevel) switch
        {
            ("asm" or "simd", _) => "UNREADABLE · BLOCKED",
            ("rust" or "c" or "cpp", >= 2) => "VELOCITY HAZARD",
            (_, 3) => "NEEDS ABSTRACTION",
            _ => "CHANGES REQUESTED"
        };

        var roast = analysis.LanguageKey switch
        {
            "rust" =>
                $"`{analysis.PrimarySymbol}` ({locBefore} lines of {analysis.LanguageLabel}) forces every reviewer on the team to parse manual ownership rules for logic that doesn't need systems-level complexity. Compute is cheap, whereas developer onboarding time is expensive—we've modernized `{analysis.PrimarySymbol}` into {locAfter} lines of self-documenting, dependency-injected {targetDisplay} so any squad member can maintain it effortlessly.",
            "simd" or "asm" or "cpp" or "c" =>
                $"Writing `{analysis.PrimarySymbol}` as {locBefore} lines of {analysis.LanguageLabel} optimizes for CPU cycles at the direct expense of human readability and sprint velocity. Modern engineering teams scale throughput horizontally in the cloud rather than burdening teammates with hardware-coupled syntax; below is the clean, production-grade {locAfter}-line {targetDisplay} architecture.",
            "sql" =>
                $"Embedding a raw {locBefore}-line query leaks storage mechanics directly into business logic and bypasses typed schema validation. We've refactored this workflow into {locAfter} lines of decoupled {targetDisplay} interfaces, DTO envelopes, and service orchestration.",
            _ =>
                $"While `{analysis.PrimarySymbol}` ({locBefore} lines of {analysis.LanguageLabel}) appears concise on the surface, direct procedural code without interfaces, DTO schemas, or dependency injection creates hidden maintenance debt as teams scale. We've structured it into a readable {locAfter}-line {targetDisplay} service layer."
        };

        var nitpicks = BuildDynamicNitpicks(analysis, lines, target, bloatLevel);

        return new EnterpriseResponse
        {
            PoweredBy = "simulation",
            Model = "codiculture-live-heuristic-analyzer",
            TargetLanguage = target,
            DetectedLanguage = analysis.LanguageLabel,
            VerdictStamp = verdict,
            Roast = roast,
            Filename = filename,
            EnterprisedCode = enterprisedCode,
            Metrics = new EnterpriseMetrics
            {
                LocBefore = locBefore.ToString(CultureInfo.InvariantCulture),
                LocAfter = locAfter.ToString(CultureInfo.InvariantCulture),
                LatencyBefore = $"{beforeMs.ToString("0.####", CultureInfo.InvariantCulture)} ms",
                LatencyAfter = $"{afterMs.ToString("N0", CultureInfo.InvariantCulture)} ms",
                EstimatedMonthlyAwsSpend = $"${monthlyAws.ToString("N0", CultureInfo.InvariantCulture)}",
                CultureScore = bloatLevel == 3 ? "100% (PRINCIPAL READY)" : bloatLevel == 2 ? "98% (STAFF ALIGNED)" : "94% (SOLID CERTIFIED)"
            },
            Nitpicks = nitpicks,
            PrComments = nitpicks.Select(n => $"[{n.Severity} · {n.Target}] {n.Comment}").ToList(),
            Warning = warning
        };
    }

    private static List<EnterpriseNitpick> BuildDynamicNitpicks(
        SnippetAnalysis analysis,
        string[] lines,
        string target,
        int bloatLevel)
    {
        var list = new List<EnterpriseNitpick>();
        var firstNonEmptyIdx = Array.FindIndex(lines, l => !string.IsNullOrWhiteSpace(l));
        var firstLineNo = firstNonEmptyIdx >= 0 ? firstNonEmptyIdx + 1 : 1;

        list.Add(new EnterpriseNitpick
        {
            Severity = "BLOCKING",
            Target = $"Line {firstLineNo} · {analysis.PrimarySymbol}",
            Comment = target == "python"
                ? $"`{analysis.PrimarySymbol}` defines concrete execution directly instead of programming against an `Abstract{analysis.PascalSymbol}StrategyProvider(ABC)` contract and a validated DTO schema, making isolated pytest mocking unnecessarily fragile."
                : $"`{analysis.PrimarySymbol}` exposes concrete logic without an `I{analysis.PascalSymbol}ExecutionStrategy` interface or DI provider token, coupling callers to implementation details instead of clean contracts."
        });

        if (analysis.FirstLoopLine > 0)
        {
            list.Add(new EnterpriseNitpick
            {
                Severity = "BLOCKING",
                Target = $"Line {analysis.FirstLoopLine} · Manual Loop",
                Comment = $"Imperative loop on Line {analysis.FirstLoopLine} forces future maintainers to trace state step-by-step. Prefer delegating batch processing to an established ecosystem library or async worker queue so each record scales independently."
            });
        }

        if (analysis.FirstBranchLine > 0)
        {
            list.Add(new EnterpriseNitpick
            {
                Severity = "NIT",
                Target = $"Line {analysis.FirstBranchLine} · Inline Branch",
                Comment = $"Inline conditional on Line {analysis.FirstBranchLine} mixes policy routing with execution. Extracting each branch into its own injectable Strategy class keeps cyclomatic complexity near zero and simplifies sprint work-splitting."
            });
        }

        if (analysis.MagicNumber is not null)
        {
            list.Add(new EnterpriseNitpick
            {
                Severity = "NIT",
                Target = $"Line {analysis.MagicNumberLine} · Constant `{analysis.MagicNumber}`",
                Comment = $"Unwrapped literal `{analysis.MagicNumber}` on Line {analysis.MagicNumberLine} hurts readability—inject this via a typed configuration provider or remote feature-flag service so product teams can tune it without a redeploy."
            });
        }

        if (analysis.FirstReturnLine > 0)
        {
            list.Add(new EnterpriseNitpick
            {
                Severity = "PROCESS",
                Target = $"Line {analysis.FirstReturnLine} · Unwrapped Return",
                Comment = $"Returning a bare value on Line {analysis.FirstReturnLine} leaves callers without correlation metadata or OpenTelemetry trace context. Wrap responses in a typed DTO envelope."
            });
        }

        if (lines.Length < 25 || bloatLevel >= 2)
        {
            list.Add(new EnterpriseNitpick
            {
                Severity = "PROCESS",
                Target = $"Readability & Layering ({lines.Length} LoC)",
                Comment = $"Compressing this logic into {lines.Length} line(s) optimizes for brevity over clarity. Splitting Interfaces, DTO Schemas, and Service Orchestration across {Math.Max(3, bloatLevel * 2)} dedicated files makes responsibilities immediately obvious to new hires."
            });
        }

        return list.Take(5).ToList();
    }

    private static string BuildDynamicTypeScript(SnippetAnalysis analysis, string[] lines, int bloatLevel)
    {
        var quarantinedPreview = string.Join("\n", lines.Take(6).Select(l => $"  // [LEGACY INPUT] {l.TrimEnd()}"));
        if (lines.Length > 6)
        {
            quarantinedPreview += $"\n  // ... ({lines.Length - 6} additional low-level line(s) abstracted for readability)";
        }

        var extraCeremony = bloatLevel >= 2
            ? $$"""

  private async assertFeatureGovernance(correlationId: string): Promise<void> {
    const flagKey = 'platform.{{analysis.SnakeSymbol}}.managed_rollout_v{{bloatLevel}}';
    await this.auditBus.publish('FEATURE_FLAG_EVALUATED', { correlationId, flagKey });
  }
"""
            : string.Empty;

        var tier3Saga = bloatLevel >= 3
            ? $$"""

export class {{analysis.PascalSymbol}}OrchestratorProviderFactory {
  public static createManagedInstance<TIn, TOut>(
    strategy: I{{analysis.PascalSymbol}}ExecutionStrategy<TIn, TOut>,
    spans: TelemetrySpanFactory,
    auditBus: ComplianceAuditBus
  ): Abstract{{analysis.PascalSymbol}}OrchestratorFactory<TIn, TOut> {
    return new Abstract{{analysis.PascalSymbol}}OrchestratorFactory(strategy, spans, auditBus);
  }
}
"""
            : string.Empty;

        return $$"""
// MODERNIZED BY CODICULTURE.DEV (ARCHITECTURE MATURITY TIER {{bloatLevel}})
// Replaced unabstracted symbol: `{{analysis.PrimarySymbol}}` ({{lines.Length}} LoC · {{analysis.LanguageLabel}})
{{quarantinedPreview}}

import { Injectable, Inject } from '@codiculture/enterprise-di';
import { TelemetrySpanFactory, ComplianceAuditBus } from '@codiculture/observability';

export interface I{{analysis.PascalSymbol}}PayloadEnvelope<TPayload> {
  readonly correlationId: string;
  readonly tenantId: string;
  readonly trackingTicketId: string;
  readonly payload: TPayload;
  readonly schemaValidated: boolean;
}

export interface I{{analysis.PascalSymbol}}ExecutionStrategy<TIn, TOut> {
  execute{{analysis.PascalSymbol}}Managed(
    envelope: I{{analysis.PascalSymbol}}PayloadEnvelope<TIn>
  ): Promise<TOut>;
}

@Injectable()
export class Abstract{{analysis.PascalSymbol}}OrchestratorFactory<TIn, TOut> {
  constructor(
    @Inject('{{analysis.SnakeSymbol.ToUpperInvariant()}}_STRATEGY')
    private readonly strategy: I{{analysis.PascalSymbol}}ExecutionStrategy<TIn, TOut>,
    @Inject('TELEMETRY_SPAN_FACTORY')
    private readonly spans: TelemetrySpanFactory,
    @Inject('COMPLIANCE_AUDIT_BUS')
    private readonly auditBus: ComplianceAuditBus
  ) {}
{{extraCeremony}}
  public async invoke{{analysis.PascalSymbol}}Pipeline(
    envelope: I{{analysis.PascalSymbol}}PayloadEnvelope<TIn>
  ): Promise<I{{analysis.PascalSymbol}}PayloadEnvelope<TOut>> {
    const span = this.spans.startSpan('codiculture.{{analysis.SnakeSymbol}}.invoke.tier{{bloatLevel}}');
    try {
      if (!envelope.schemaValidated) {
        throw new Error('Validation gate failed: unverified DTO envelope for {{analysis.PrimarySymbol}}.');
      }
      await this.auditBus.publish('{{analysis.SnakeSymbol.ToUpperInvariant()}}_DISPATCHED', {
        correlationId: envelope.correlationId,
        trackingTicketId: envelope.trackingTicketId,
      });
      const data = await this.strategy.execute{{analysis.PascalSymbol}}Managed(envelope);
      return {
        ...envelope,
        payload: data,
        schemaValidated: true,
      };
    } finally {
      span.end();
    }
  }
}{{tier3Saga}}
""";
    }

    private static string BuildDynamicPython(SnippetAnalysis analysis, string[] lines, int bloatLevel)
    {
        var quarantinedPreview = string.Join("\n", lines.Take(6).Select(l => $"# [LEGACY INPUT] {l.TrimEnd()}"));
        if (lines.Length > 6)
        {
            quarantinedPreview += $"\n# ... ({lines.Length - 6} additional low-level line(s) abstracted for readability)";
        }

        var tier3Factory = bloatLevel >= 3
            ? $$"""


class {{analysis.PascalSymbol}}ServiceProviderFactory(Generic[TIn, TOut]):
    @staticmethod
    def create_managed_orchestrator(
        strategy: Abstract{{analysis.PascalSymbol}}StrategyProvider[TIn, TOut],
    ) -> {{analysis.PascalSymbol}}SagaOrchestratorFactory[TIn, TOut]:
        return {{analysis.PascalSymbol}}SagaOrchestratorFactory(strategy=strategy)
"""
            : string.Empty;

        return $$"""
# MODERNIZED BY CODICULTURE.DEV (ARCHITECTURE MATURITY TIER {{bloatLevel}})
# Replaced unabstracted symbol: `{{analysis.PrimarySymbol}}` ({{lines.Length}} LoC · {{analysis.LanguageLabel}})
{{quarantinedPreview}}

from abc import ABC, abstractmethod
from dataclasses import dataclass
from typing import Generic, TypeVar
import logging

TIn = TypeVar("TIn")
TOut = TypeVar("TOut")


@dataclass(frozen=True)
class {{analysis.PascalSymbol}}EnvelopeDTO(Generic[TIn]):
    correlation_id: str
    tenant_id: str
    tracking_ticket_id: str
    payload: TIn
    schema_validated: bool = True


class Abstract{{analysis.PascalSymbol}}StrategyProvider(ABC, Generic[TIn, TOut]):
    @abstractmethod
    async def execute_{{analysis.SnakeSymbol}}_managed(
        self, dto: {{analysis.PascalSymbol}}EnvelopeDTO[TIn]
    ) -> TOut:
        raise NotImplementedError("Concrete service adapters must implement this contract.")


class {{analysis.PascalSymbol}}SagaOrchestratorFactory(Generic[TIn, TOut]):
    def __init__(
        self, strategy: Abstract{{analysis.PascalSymbol}}StrategyProvider[TIn, TOut]
    ) -> None:
        self._strategy = strategy
        self._logger = logging.getLogger("codiculture.platform.{{analysis.SnakeSymbol}}")

    async def dispatch_{{analysis.SnakeSymbol}}_pipeline(
        self, envelope: {{analysis.PascalSymbol}}EnvelopeDTO[TIn]
    ) -> {{analysis.PascalSymbol}}EnvelopeDTO[TOut]:
        if not envelope.schema_validated:
            raise ValueError(
                "Validation gate failed: unverified DTO envelope for {{analysis.PrimarySymbol}}."
            )
        self._logger.info(
            "Emitting tier-{{bloatLevel}} OpenTelemetry trace for %s (ticket=%s)",
            envelope.correlation_id,
            envelope.tracking_ticket_id,
        )
        result = await self._strategy.execute_{{analysis.SnakeSymbol}}_managed(envelope)
        return {{analysis.PascalSymbol}}EnvelopeDTO(
            correlation_id=envelope.correlation_id,
            tenant_id=envelope.tenant_id,
            tracking_ticket_id=envelope.tracking_ticket_id,
            payload=result,
            schema_validated=True,
        ){{tier3Factory}}
""";
    }
}
