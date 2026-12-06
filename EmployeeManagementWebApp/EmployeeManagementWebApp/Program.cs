using System.Text.Json;
using Microsoft.AspNetCore.HttpOverrides;

// Hosts the static single-page frontend in wwwroot and tells it where the API lives.
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks();
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

var app = builder.Build();

var apiBaseUrl = (app.Configuration["ApiBaseUrl"] ?? string.Empty).TrimEnd('/');
if (string.IsNullOrEmpty(apiBaseUrl))
{
    throw new InvalidOperationException("ApiBaseUrl must be configured (e.g. https://api.example.com).");
}
var apiOrigin = new Uri(apiBaseUrl).GetLeftPart(UriPartial.Authority);

app.UseForwardedHeaders();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}
if (app.Configuration.GetValue("UseHttpsRedirection", true))
{
    app.UseHttpsRedirection();
}

app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers.ContentSecurityPolicy =
        $"default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; " +
        $"connect-src 'self' {apiOrigin}; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
    headers.XContentTypeOptions = "nosniff";
    headers["Referrer-Policy"] = "no-referrer";
    await next();
});

// Runtime configuration for the frontend, so one build works in every environment.
var configScript = $"window.APP_CONFIG = {JsonSerializer.Serialize(new { apiBaseUrl })};";
app.MapGet("/config.js", (HttpContext ctx) =>
{
    ctx.Response.Headers.CacheControl = "no-store";
    return Results.Text(configScript, "text/javascript");
});

app.UseDefaultFiles();
app.UseStaticFiles();
app.MapHealthChecks("/health");

app.Run();
