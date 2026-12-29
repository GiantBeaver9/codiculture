using System.Net;
using System.Text;
using System.Threading.RateLimiting;
using Codiculture.Models;
using Codiculture.Services;

var builder = WebApplication.CreateBuilder(args);

// Load optional .env files from content root or base directory (supports SmarterASP.NET .env & double-underscore keys)
LoadDotEnvFiles(builder.Configuration, builder.Environment.ContentRootPath, AppContext.BaseDirectory);

// Support gitignored local overrides with live reload
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);
builder.Configuration.AddEnvironmentVariables();

builder.Services.AddHttpClient("HuggingFace", client =>
{
    client.Timeout = TimeSpan.FromSeconds(45);
});

builder.Services.AddSingleton<EnterpriseReformerService>();
builder.Services.AddSingleton<CertificationService>();
builder.Services.AddSingleton<BlogService>();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.ContentType = "application/json";
        await context.HttpContext.Response.WriteAsJsonAsync(new
        {
            error = "Rate limit reached (60 live reviews/min). Pause a moment and paste again."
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

static string ResolveOrigin(HttpRequest req)
{
    var proto = req.Headers["X-Forwarded-Proto"].FirstOrDefault();
    var scheme = !string.IsNullOrWhiteSpace(proto) ? proto.Split(',')[0].Trim() : req.Scheme;
    var forwardedHost = req.Headers["X-Forwarded-Host"].FirstOrDefault();
    var host = !string.IsNullOrWhiteSpace(forwardedHost) ? forwardedHost.Split(',')[0].Trim() : req.Host.Value;
    return $"{scheme}://{host}";
}

// Serve Let's Encrypt HTTP-01 challenge tokens (extensionless files under wwwroot/.well-known/acme-challenge/)
app.MapGet("/.well-known/acme-challenge/{token}", (string token, IWebHostEnvironment env) =>
{
    if (string.IsNullOrWhiteSpace(token) || token.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || token.Contains(".."))
    {
        return Results.NotFound();
    }

    var challengePath = Path.Combine(env.WebRootPath, ".well-known", "acme-challenge", token);
    return File.Exists(challengePath)
        ? Results.Text(File.ReadAllText(challengePath).Trim(), "text/plain; charset=utf-8")
        : Results.NotFound();
});

// Clean page routes for Certification & Editorial Blog
app.MapGet("/certified", (IWebHostEnvironment env) =>
{
    var file = Path.Combine(env.WebRootPath, "certified.html");
    return Results.File(file, "text/html; charset=utf-8");
});

app.MapGet("/blog", (IWebHostEnvironment env) =>
{
    var file = Path.Combine(env.WebRootPath, "blog.html");
    return Results.File(file, "text/html; charset=utf-8");
});

// Individual blog post route with server-injected Open Graph meta tags for rich social/LinkedIn unfurling
app.MapGet("/blog/{slug}", async (string slug, HttpContext ctx, IWebHostEnvironment env, BlogService blog) =>
{
    var templatePath = Path.Combine(env.WebRootPath, "blog.html");
    var html = await File.ReadAllTextAsync(templatePath, Encoding.UTF8);
    var post = blog.GetPost(slug);
    if (post is not null)
    {
        var safeTitle = WebUtility.HtmlEncode($"{post.Title} | codiculture.dev Editorial");
        var safeSummary = WebUtility.HtmlEncode(post.Summary);
        var safeUrl = WebUtility.HtmlEncode($"{ResolveOrigin(ctx.Request)}/blog/{Uri.EscapeDataString(post.Slug)}");

        html = html
            .Replace("<title>Editorial Dispatches on Velocity &amp; Clean Abstractions | codiculture.dev</title>",
                     $"<title>{safeTitle}</title>", StringComparison.Ordinal)
            .Replace("<!-- OG_POST_META -->",
                $"""
                <meta property="og:type" content="article">
                <meta property="og:title" content="{safeTitle}">
                <meta property="og:description" content="{safeSummary}">
                <meta property="og:url" content="{safeUrl}">
                """, StringComparison.Ordinal);
    }
    return Results.Content(html, "text/html; charset=utf-8");
});

// Health & configuration status
app.MapGet("/api/health", (EnterpriseReformerService reformer, BlogService blog) => Results.Ok(new
{
    status = "synergistic",
    huggingFaceConfigured = reformer.HasToken(),
    model = reformer.ResolveModel(),
    blogPublishingConfigured = blog.HasAdminKey(),
    approvedLanguages = new[] { "typescript", "python" }
}));

// Live Enterprise Code Reformer
app.MapPost("/api/enterprise", async (
    EnterpriseRequest request,
    EnterpriseReformerService reformer,
    CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.Code))
    {
        return Results.BadRequest(new { error = "Please paste unvalidated code to modernize." });
    }

    if (request.Code.Length > 8000)
    {
        return Results.BadRequest(new { error = "Code snippet exceeds 8,000 characters. Split it into decoupled services first." });
    }

    var result = await reformer.EnterpriseAsync(request, ct);
    return Results.Ok(result);
}).RequireRateLimiting("enterprise-api");

// True/False Certification Assessment & Real Credential Issuance
app.MapPost("/api/certifications", (
    CertificationIssueRequest request,
    HttpContext ctx,
    CertificationService certs) =>
{
    if (string.IsNullOrWhiteSpace(request.Name))
    {
        return Results.BadRequest(new { passed = false, error = "Please enter your full name as it should appear on LinkedIn." });
    }

    var (passed, notes) = certs.GradeQuiz(request.Answers);
    if (!passed)
    {
        return Results.Ok(new
        {
            passed = false,
            remediation = notes
        });
    }

    var record = certs.IssueCredential(request.Name, request.Role, ResolveOrigin(ctx.Request));
    return Results.Ok(new
    {
        passed = true,
        credential = record
    });
}).RequireRateLimiting("enterprise-api");

// Official LinkedIn "Show Credential" Verification Page & Dynamic OG Badge
app.MapGet("/verify/{certId}", (
    string certId,
    string? n,
    string? r,
    int? y,
    int? m,
    HttpContext ctx,
    CertificationService certs) =>
{
    var origin = ResolveOrigin(ctx.Request);
    var record = certs.ResolveForVerification(certId, n, r, y, m, origin);
    var html = certs.RenderVerificationHtml(record, certId, origin);
    return Results.Content(html, "text/html; charset=utf-8");
});

app.MapGet("/api/og/cert/{certId}.svg", (string certId, string? n, CertificationService certs) =>
{
    var svg = certs.RenderBadgeSvg(certId, n);
    return Results.Content(svg, "image/svg+xml; charset=utf-8");
});

// Editorial Blog Endpoints
app.MapGet("/api/posts", (BlogService blog) => Results.Ok(blog.ListPosts()));

app.MapGet("/api/posts/{slug}", (string slug, BlogService blog) =>
{
    var post = blog.GetPost(slug);
    return post is null
        ? Results.NotFound(new { error = "Editorial dispatch not found." })
        : Results.Ok(post);
});

app.MapPost("/api/posts", (
    CreateBlogPostRequest request,
    HttpContext ctx,
    BlogService blog) =>
{
    if (!blog.HasAdminKey())
    {
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }

    var authHeader = ctx.Request.Headers["X-Blog-Admin-Key"].FirstOrDefault();
    if (!blog.ValidateAdminKey(authHeader))
    {
        return Results.Unauthorized();
    }

    if (string.IsNullOrWhiteSpace(request.Title) || string.IsNullOrWhiteSpace(request.Markdown))
    {
        return Results.BadRequest(new { error = "Both a headline and Markdown article body are required." });
    }

    var created = blog.PublishPost(request);
    return Results.Ok(created);
}).RequireRateLimiting("enterprise-api");

app.Run();

static void LoadDotEnvFiles(IConfigurationBuilder configuration, params string[] directories)
{
    var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

    foreach (var dir in directories.Where(d => !string.IsNullOrWhiteSpace(d)).Distinct(StringComparer.OrdinalIgnoreCase))
    {
        var envFile = Path.Combine(dir, ".env");
        if (!File.Exists(envFile)) continue;

        foreach (var rawLine in File.ReadAllLines(envFile))
        {
            var line = rawLine.Trim();
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#')) continue;
            if (line.StartsWith("export ", StringComparison.OrdinalIgnoreCase))
            {
                line = line[7..].TrimStart();
            }

            var eq = line.IndexOf('=');
            if (eq <= 0) continue;

            var key = line[..eq].Trim();
            var value = line[(eq + 1)..].Trim();
            if (value.Length >= 2 &&
                ((value[0] == '"' && value[^1] == '"') || (value[0] == '\'' && value[^1] == '\'')))
            {
                value = value[1..^1];
            }

            if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(value)) continue;

            values[key.Replace("__", ":")] = value;
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(key)))
            {
                Environment.SetEnvironmentVariable(key, value);
            }
        }
    }

    if (values.Count > 0)
    {
        configuration.AddInMemoryCollection(values);
    }
}
