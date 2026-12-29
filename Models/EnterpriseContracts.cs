using System.Text.Json.Serialization;

namespace Codiculture.Models;

public sealed class EnterpriseRequest
{
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// Must be "typescript" or "python". Anything else is forcibly corrected to TypeScript.
    /// </summary>
    public string TargetLanguage { get; set; } = "typescript";

    /// <summary>
    /// 1 = SOLID-Compliant, 2 = Staff Architect, 3 = Principal Thought Leader (Maximum Synergy)
    /// </summary>
    public int BloatLevel { get; set; } = 3;
}

public sealed class EnterpriseMetrics
{
    [JsonPropertyName("locBefore")]
    public string LocBefore { get; set; } = "0";

    [JsonPropertyName("locAfter")]
    public string LocAfter { get; set; } = "0";

    [JsonPropertyName("latencyBefore")]
    public string LatencyBefore { get; set; } = "0.001 ms";

    [JsonPropertyName("latencyAfter")]
    public string LatencyAfter { get; set; } = "1,420 ms";

    [JsonPropertyName("estimatedMonthlyAwsSpend")]
    public string EstimatedMonthlyAwsSpend { get; set; } = "$42,000";

    [JsonPropertyName("cultureScore")]
    public string CultureScore { get; set; } = "100% (CERTIFIED)";
}

public sealed class EnterpriseNitpick
{
    [JsonPropertyName("severity")]
    public string Severity { get; set; } = "BLOCKING";

    [JsonPropertyName("target")]
    public string Target { get; set; } = string.Empty;

    [JsonPropertyName("comment")]
    public string Comment { get; set; } = string.Empty;
}

public sealed class EnterpriseResponse
{
    [JsonPropertyName("poweredBy")]
    public string PoweredBy { get; set; } = "huggingface";

    [JsonPropertyName("model")]
    public string Model { get; set; } = string.Empty;

    [JsonPropertyName("targetLanguage")]
    public string TargetLanguage { get; set; } = "typescript";

    [JsonPropertyName("detectedLanguage")]
    public string DetectedLanguage { get; set; } = string.Empty;

    [JsonPropertyName("verdictStamp")]
    public string VerdictStamp { get; set; } = "PR REJECTED";

    [JsonPropertyName("roast")]
    public string Roast { get; set; } = string.Empty;

    [JsonPropertyName("filename")]
    public string Filename { get; set; } = string.Empty;

    [JsonPropertyName("enterprisedCode")]
    public string EnterprisedCode { get; set; } = string.Empty;

    [JsonPropertyName("metrics")]
    public EnterpriseMetrics Metrics { get; set; } = new();

    [JsonPropertyName("nitpicks")]
    public List<EnterpriseNitpick> Nitpicks { get; set; } = new();

    [JsonPropertyName("prComments")]
    public List<string> PrComments { get; set; } = new();

    [JsonPropertyName("warning")]
    public string? Warning { get; set; }
}
