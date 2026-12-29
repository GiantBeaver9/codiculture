using System.Threading.RateLimiting;
using Codiculture.Models;
using Codiculture.Services;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpClient("HuggingFace", client =>
{
    client.Timeout = TimeSpan.FromSeconds(45);
});

builder.Services.AddSingleton<EnterpriseReformerService>();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("enterprise-api", opt =>
    {
        opt.PermitLimit = 15;
        opt.Window = TimeSpan.FromMinutes(1);
        opt.QueueLimit = 0;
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
