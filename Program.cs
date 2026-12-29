using System.Threading.RateLimiting;
using Codiculture.Models;
using Codiculture.Services;

var builder = WebApplication.CreateBuilder(args);

// Support gitignored local overrides (e.g. HuggingFace:ApiToken) with live reload
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

builder.Services.AddHttpClient("HuggingFace", client =>
{
    client.Timeout = TimeSpan.FromSeconds(45);
});

builder.Services.AddSingleton<EnterpriseReformerService>();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.ContentType = "application/json";
        await context.HttpContext.Response.WriteAsJsonAsync(new
        {
            error = "Rate limit reached (60 live reviews/min). Even Staff Architects need a coffee break—pause a moment and paste again."
        }, cancellationToken: token);
    };

    options.AddPolicy("enterprise-api", httpContext =>
    {
        var clientKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "anonymous";
        return RateLimitPartition.GetFixedWindowLimiter(clientKey, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 60,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        });
    });
});

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRateLimiter();

app.MapGet("/api/health", (EnterpriseReformerService reformer) => Results.Ok(new
{
    status = "synergistic",
    huggingFaceConfigured = reformer.HasToken(),
    model = reformer.ResolveModel(),
    approvedLanguages = new[] { "typescript", "python" }
}));

app.MapPost("/api/enterprise", async (
    EnterpriseRequest request,
    EnterpriseReformerService reformer,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.Code))
    {
        return Results.BadRequest(new { error = "Please paste some dangerously clean code to enterprise-ify." });
    }

    if (request.Code.Length > 8000)
    {
        return Results.BadRequest(new { error = "Code snippet exceeds 8,000 characters. Please split it into 14 microservices first." });
    }

    var result = await reformer.EnterpriseAsync(request, ct);
    return Results.Ok(result);
}).RequireRateLimiting("enterprise-api");

app.Run();
