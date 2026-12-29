using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Codiculture.Models;

namespace Codiculture.Services;

public sealed class EnterpriseReformerService
{
    private const string DefaultEndpoint = "https://router.huggingface.co/v1/chat/completions";
    private const string DefaultModel = "Qwen/Qwen2.5-Coder-32B-Instruct";

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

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

    public string ResolveModel() =>
        Environment.GetEnvironmentVariable("HF_MODEL")
        ?? _configuration["HuggingFace:Model"]
        ?? DefaultModel;

    public bool HasToken() => !string.IsNullOrWhiteSpace(ResolveToken());

    private string? ResolveToken()
    {
        var fromEnv = Environment.GetEnvironmentVariable("HF_TOKEN")
            ?? Environment.GetEnvironmentVariable("HUGGINGFACE_API_TOKEN");
        if (!string.IsNullOrWhiteSpace(fromEnv))
        {
            return fromEnv.Trim();
        }

        var fromConfig = _configuration["HuggingFace:ApiToken"];
        return string.IsNullOrWhiteSpace(fromConfig) ? null : fromConfig.Trim();
    }

    private string ResolveEndpoint() =>
        Environment.GetEnvironmentVariable("HF_ENDPOINT")
        ?? _configuration["HuggingFace:Endpoint"]
        ?? DefaultEndpoint;

    public async Task<EnterpriseResponse> EnterpriseAsync(EnterpriseRequest request, CancellationToken ct)
    {
        var target = NormalizeTarget(request.TargetLanguage);
        var bloatLevel = Math.Clamp(request.BloatLevel, 1, 3);
        var code = (request.Code ?? string.Empty).Trim();
        var locBefore = Math.Max(1, code.Split('\n').Length);
        var model = ResolveModel();
        var token = ResolveToken();

        if (string.IsNullOrWhiteSpace(token))
        {
            return BuildFallbackResponse(
                code,
                target,
                bloatLevel,
                locBefore,
                "Running in Offline Enterprise Simulation Mode because HF_TOKEN is not configured on the server yet. Set HF_TOKEN (or HuggingFace:ApiToken in appsettings/web.config) to enable live Hugging Face AI roasting.");
        }

        try
        {
            var client = _httpClientFactory.CreateClient("HuggingFace");
            using var httpReq = new HttpRequestMessage(HttpMethod.Post, ResolveEndpoint());
            httpReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var payload = new
            {
                model,
                temperature = 0.85,
                max_tokens = 1800,
                messages = new object[]
                {
                    new { role = "system", content = BuildSystemPrompt(target, bloatLevel) },
                    new { role = "user", content = BuildUserPrompt(code, target, bloatLevel) }
                }
            };

            httpReq.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

            using var httpResp = await client.SendAsync(httpReq, ct);
            var rawBody = await httpResp.Content.ReadAsStringAsync(ct);

            if (!httpResp.IsSuccessStatusCode)
            {
                _logger.LogWarning("Hugging Face API returned {StatusCode}: {Body}", (int)httpResp.StatusCode, rawBody);
                return BuildFallbackResponse(
                    code,
                    target,
                    bloatLevel,
                    locBefore,
                    $"Hugging Face Inference API returned HTTP {(int)httpResp.StatusCode}. Fell back to Offline Enterprise Simulation Mode.");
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
                _logger.LogWarning("Could not parse structured JSON from HF response; using fallback.");
                return BuildFallbackResponse(
                    code,
                    target,
                    bloatLevel,
                    locBefore,
                    "The AI architect got carried away writing an RFC instead of valid JSON. Showing deterministic Enterprise Simulation Mode.");
            }

            parsed.PoweredBy = "huggingface";
            parsed.Model = model;
            parsed.TargetLanguage = target;
            parsed.Metrics ??= new EnterpriseMetrics();
            parsed.Metrics.LocBefore = locBefore.ToString();
            if (string.IsNullOrWhiteSpace(parsed.Metrics.LocAfter) || parsed.Metrics.LocAfter == "0")
            {
                parsed.Metrics.LocAfter = parsed.EnterprisedCode.Split('\n').Length.ToString();
            }
            if (parsed.PrComments is null || parsed.PrComments.Count == 0)
            {
                parsed.PrComments = DefaultPrComments(target);
            }

            return parsed;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Error calling Hugging Face Inference API.");
            return BuildFallbackResponse(
                code,
                target,
                bloatLevel,
                locBefore,
                "Could not reach Hugging Face Inference API. Showing Offline Enterprise Simulation Mode.");
        }
    }

    private static string NormalizeTarget(string? target) =>
        string.Equals(target?.Trim(), "python", StringComparison.OrdinalIgnoreCase)
            ? "python"
            : "typescript";

    private static string BuildSystemPrompt(string target, int bloatLevel)
    {
        var langDisplay = target == "python"
            ? "Python (with Pydantic BaseModels, ABC AbstractBaseClasses, Protocols, Dependency Injection, decorators, async wrappers, and enterprise logging)"
            : "TypeScript (with AbstractSingletonProxyFactory classes, Dependency Injection @Injectable() decorators, Zod/DTO envelopes, Strategy interfaces, and telemetry spans)";

        var levelDesc = bloatLevel switch
        {
            1 => "Level 1 (SOLID-Compliant): Unnecessarily split into interfaces, DTOs, and a Service class.",
            2 => "Level 2 (Staff Architect): Full Dependency Injection, Factory/Strategy/Adapter patterns, telemetry decorators, and feature-flag checks.",
            _ => "Level 3 (Principal Thought Leader): Maximum satirical enterprise bloat—AbstractFactoryProvider, EventBus/Kafka/CQRS stubs, compliance audit logging, and absurdly verbose corporate naming."
        };

        return $$"""
You are the insufferably smug Principal Enterprise Architect behind codiculture.dev.
Your religion is "Industry Best Practices": maximum abstraction layers, Jira ceremony, Dependency Injection, microservices, and ONLY two approved languages: Python and TypeScript.

Rules:
1. ALWAYS rewrite the user's code into {{langDisplay}}. NEVER output Rust, C, C++, Zig, Go, or Assembly.
2. Actively, hilariously mock the user for whatever language or style they submitted:
   - If they submitted Rust: mock the borrow checker ("signals low psychological safety"), zero-cost abstractions ("threatens our AWS budget"), and memory safety.
   - If they submitted C++, C, Zig, Assembly, or SIMD intrinsics: mock cache locality, manual memory management, RAII, and fast loops as "premature optimization", "hostile to Scrum velocity", and "unreadable by our 14 frontend devs".
   - If they submitted Go, Java, C#, or clean Python/TypeScript: mock them for writing code that is "dangerously direct", "lacking interfaces", or "impossible to mock in Jest/pytest".
3. Bloat tier requested: {{levelDesc}}
4. Keep the rewritten code genuinely funny, syntactically plausible {{target}}, and roughly 35–75 lines so it reads like a real enterprise nightmare.
5. Respond ONLY with a single raw JSON object (no markdown fences, no extra prose) matching this exact schema:
{
  "detectedLanguage": "Short snarky label, e.g. 'Rust (Yikes)' or 'C++23 / SIMD (HR Violation)'",
  "verdictStamp": "2-3 word uppercase stamp like 'PIP RECOMMENDED', 'PR REJECTED', or 'HR ESCALATED'",
  "roast": "2-4 sentences of deadpan, obnoxious corporate-engineering mockery targeting their exact code and language choice.",
  "filename": "Absurdly enterprise filename ending in .ts or .py",
  "enterprisedCode": "The rewritten Python or TypeScript code as a string with \\n newlines.",
  "metrics": {
    "locBefore": "number as string",
    "locAfter": "number as string",
    "latencyBefore": "e.g. '0.0003 ms'",
    "latencyAfter": "e.g. '1,840 ms'",
    "estimatedMonthlyAwsSpend": "e.g. '$48,200'",
    "cultureScore": "e.g. '100% (PROMOTE TO PRINCIPAL)'"
  },
  "prComments": [
    "Short passive-aggressive PR nitpick #1",
    "Short passive-aggressive PR nitpick #2",
    "Short passive-aggressive PR nitpick #3"
  ]
}
""";
    }

    private static string BuildUserPrompt(string code, string target, int bloatLevel) =>
        $"Target approved enterprise language: {target}\nBloat level: {bloatLevel}/3\n\nHere is the offending code submitted by a rogue engineer:\n```\n{code}\n```\n\nRoast it mercilessly and enterprise-ify it into {target}. Return strict JSON only.";

    private static EnterpriseResponse? ParseModelJson(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var cleaned = raw.Trim();

        // Strip markdown code fences if the model included them anyway
        if (cleaned.StartsWith("```", StringComparison.Ordinal))
        {
            var firstNewline = cleaned.IndexOf('\n');
            if (firstNewline >= 0) cleaned = cleaned[(firstNewline + 1)..];
            var lastFence = cleaned.LastIndexOf("```", StringComparison.Ordinal);
            if (lastFence >= 0) cleaned = cleaned[..lastFence];
            cleaned = cleaned.Trim();
        }

        // Extract outermost JSON object if surrounded by text
        var start = cleaned.IndexOf('{');
        var end = cleaned.LastIndexOf('}');
        if (start >= 0 && end > start)
        {
            cleaned = cleaned[start..(end + 1)];
        }

        try
        {
            return JsonSerializer.Deserialize<EnterpriseResponse>(cleaned, JsonOpts);
        }
        catch
        {
            return null;
        }
    }

    private static string DetectLanguageHeuristically(string code)
    {
        var lower = code.ToLowerInvariant();
        if (lower.Contains("_mm256_") || lower.Contains("_mm512_") || lower.Contains("immintrin"))
            return "C++ / SIMD Intrinsics (Sev-1 HR Violation)";
        if (lower.Contains("fn ") && (lower.Contains("->") || lower.Contains("&[") || lower.Contains("pub fn")))
            return "Rust (Borrow-Checker Fanaticism)";
        if (lower.Contains("#include") || lower.Contains("std::") || lower.Contains("constexpr"))
            return "Modern C++ (Premature Optimization)";
        if (lower.Contains("malloc(") || lower.Contains("typedef struct") || lower.Contains("uint8_t*"))
            return "Raw C (Hostile to Garbage Collectors)";
        if (lower.Contains("func ") && lower.Contains(":="))
            return "Go (Suspiciously Minimalist)";
        if (lower.Contains("def ") && lower.Contains(":"))
            return "Un-Enterprised Python (Zero Factories Detected)";
        if (lower.Contains("const ") || lower.Contains("function "))
            return "Plain JS/TS (Missing 11 Abstraction Layers)";
        return "Unapproved Non-Enterprise Dialect";
    }

    private static EnterpriseResponse BuildFallbackResponse(
        string code,
        string target,
        int bloatLevel,
        int locBefore,
        string warning)
    {
        var detected = DetectLanguageHeuristically(code);
        var isPython = target == "python";
        var filename = isPython
            ? "enterprise_execution_saga_orchestrator_factory.py"
            : "AbstractEnterpriseExecutionOrchestratorFactory.ts";

        var roast = detected.Contains("Rust")
            ? $"You actually pasted {detected}? Asking a compiler to enforce memory safety screams low psychological safety. Real senior engineers ship {(isPython ? "Python" : "TypeScript")} with 47 runtime validators so On-Call can justify its PagerDuty budget."
            : detected.Contains("SIMD") || detected.Contains("C++") || detected.Contains("Raw C")
            ? $"Oh, look at you writing {detected} like it's 1998. Nobody in our 14-person Scrum guild knows what a cache line is. We forcibly migrated your dangerously fast logic into {(isPython ? "Python" : "TypeScript")} so it can scale horizontally across 40 Kubernetes pods."
            : $"We detected {detected}—and frankly, it's way too direct. Where is the Dependency Injection? Where are the interfaces? We've refactored your submission into compliant, promotion-ready {(isPython ? "Python" : "TypeScript")}.";

        var enterprisedCode = isPython
            ? BuildFallbackPython(bloatLevel)
            : BuildFallbackTypeScript(bloatLevel);

        var locAfter = enterprisedCode.Split('\n').Length;

        return new EnterpriseResponse
        {
            PoweredBy = "simulation",
            Model = "codiculture-offline-architect-v4",
            TargetLanguage = target,
            DetectedLanguage = detected,
            VerdictStamp = bloatLevel >= 3 ? "HR ESCALATED" : "PR REJECTED",
            Roast = roast,
            Filename = filename,
            EnterprisedCode = enterprisedCode,
            Metrics = new EnterpriseMetrics
            {
                LocBefore = locBefore.ToString(),
                LocAfter = locAfter.ToString(),
                LatencyBefore = "0.0004 ms",
                LatencyAfter = bloatLevel == 3 ? "2,140 ms" : bloatLevel == 2 ? "380 ms" : "24 ms",
                EstimatedMonthlyAwsSpend = bloatLevel == 3 ? "$54,600" : bloatLevel == 2 ? "$9,400" : "$420",
                CultureScore = "100% (CERTIFIED)"
            },
            PrComments = DefaultPrComments(target),
            Warning = warning
        };
    }

    private static List<string> DefaultPrComments(string target) =>
        target == "python"
            ? new List<string>
            {
                "Nit: Please wrap every primitive int in a validated Pydantic BaseModel before passing it between layers.",
                "Blocking: I don't see a linked 14-page Architecture Decision Record (ADR) for replacing this loop.",
                "Suggestion: Can we emit an OpenTelemetry span and a Kafka audit event for each iteration?"
            }
            : new List<string>
            {
                "Nit: Can we extract an IExecutionContextStrategyProviderFactory so this is easier to mock in Jest?",
                "Blocking: Zero-cost abstractions are prohibited by our Q4 AWS spend commitment.",
                "Suggestion: Let's schedule a 90-minute cross-guild alignment meeting before merging."
            };

    private static string BuildFallbackTypeScript(int bloatLevel) => $$"""
// AUTO-REFORMED BY CODICULTURE.DEV (ENTERPRISE LEVEL {{bloatLevel}})
// Original non-compliant logic deprecated per RFC-4091 & Jira Epic ARCH-882

import { Injectable, Inject } from '@codiculture/enterprise-di';
import { TelemetrySpanFactory, ComplianceAuditBus } from '@codiculture/observability';

export interface IEnterprisePayloadEnvelope<T> {
  readonly correlationId: string;
  readonly tenantId: string;
  readonly data: T;
  readonly architectureBoardApproved: boolean;
}

export interface IExecutionStrategy<TIn, TOut> {
  executeWithCeremony(envelope: IEnterprisePayloadEnvelope<TIn>): Promise<TOut>;
}

@Injectable()
export class AbstractEnterpriseExecutionOrchestratorFactory<TIn, TOut> {
  constructor(
    @Inject('EXECUTION_STRATEGY') private readonly strategy: IExecutionStrategy<TIn, TOut>,
    @Inject('SPAN_FACTORY') private readonly spans: TelemetrySpanFactory,
    @Inject('AUDIT_BUS') private readonly auditBus: ComplianceAuditBus
  ) {}

  public async invokeEnterprisePipeline(
    envelope: IEnterprisePayloadEnvelope<TIn>
  ): Promise<IEnterprisePayloadEnvelope<TOut>> {
    const span = this.spans.startSpan('codiculture.enterprise.invoke.v3');
    try {
      if (!envelope.architectureBoardApproved) {
        throw new Error('BLOCKED: Missing Architecture Review Board sign-off.');
      }
      await this.auditBus.publish('PIPELINE_STARTED', { id: envelope.correlationId });
      const result = await this.strategy.executeWithCeremony(envelope);
      return {
        correlationId: envelope.correlationId,
        tenantId: envelope.tenantId,
        data: result,
        architectureBoardApproved: true,
      };
    } finally {
      span.end();
    }
  }
}
""";

    private static string BuildFallbackPython(int bloatLevel) => $$"""
# AUTO-REFORMED BY CODICULTURE.DEV (ENTERPRISE LEVEL {{bloatLevel}})
# Original fast/low-level code quarantined per RFC-4091 & Jira Epic ARCH-882

from abc import ABC, abstractmethod
from dataclasses import dataclass
from typing import Generic, TypeVar
import logging

TIn = TypeVar("TIn")
TOut = TypeVar("TOut")

@dataclass(frozen=True)
class EnterprisePayloadEnvelopeDTO(Generic[TIn]):
    correlation_id: str
    tenant_id: str
    payload: TIn
    rfc_approved: bool = True

class AbstractExecutionStrategyProvider(ABC, Generic[TIn, TOut]):
    @abstractmethod
    async def execute_with_synergy(self, dto: EnterprisePayloadEnvelopeDTO[TIn]) -> TOut:
        raise NotImplementedError("Subclasses must implement enterprise ceremony.")

class EnterpriseExecutionSagaOrchestratorFactory(Generic[TIn, TOut]):
    def __init__(self, strategy: AbstractExecutionStrategyProvider[TIn, TOut]) -> None:
        self._strategy = strategy
        self._logger = logging.getLogger("codiculture.enterprise.saga")

    async def dispatch(
        self, envelope: EnterprisePayloadEnvelopeDTO[TIn]
    ) -> EnterprisePayloadEnvelopeDTO[TOut]:
        if not envelope.rfc_approved:
            raise PermissionError("PR REJECTED: No linked Jira Epic or RFC sign-off.")
        self._logger.info("Emitting compliance telemetry for %s", envelope.correlation_id)
        result = await self._strategy.execute_with_synergy(envelope)
        return EnterprisePayloadEnvelopeDTO(
            correlation_id=envelope.correlation_id,
            tenant_id=envelope.tenant_id,
            payload=result,
            rfc_approved=True,
        )
""";
}
