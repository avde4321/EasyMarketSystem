using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.StaticFiles;
using Yarp.ReverseProxy.Configuration;

var builder = WebApplication.CreateBuilder(args);
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
    options.KnownProxies.Add(IPAddress.Loopback);
    options.KnownProxies.Add(IPAddress.IPv6Loopback);
});

// Only API paths are forwarded; the upstream address cannot be chosen by a client.
builder.Services.AddReverseProxy().LoadFromMemory(
    new[] { new RouteConfig { RouteId = "api", ClusterId = "api", Match = new RouteMatch { Path = "/api/{**remainder}" } } },
    new[] { new ClusterConfig { ClusterId = "api", Destinations = new Dictionary<string, DestinationConfig>
    {
        ["iis"] = new() { Address = "http://127.0.0.1:8080/" }
    } } });

var app = builder.Build();
app.UseForwardedHeaders();
var contentTypes = new FileExtensionContentTypeProvider();
contentTypes.Mappings[".dat"] = "application/octet-stream";
contentTypes.Mappings[".webcil"] = "application/octet-stream";
contentTypes.Mappings[".dll"] = "application/octet-stream";
contentTypes.Mappings[".wasm"] = "application/wasm";
app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    ContentTypeProvider = contentTypes,
    OnPrepareResponse = context =>
    {
        // Stable boot and stylesheet URLs must be revalidated after every release.
        var extension = Path.GetExtension(context.File.Name).ToLowerInvariant();
        if (extension is ".html" or ".css" or ".js" or ".json")
            context.Context.Response.Headers.CacheControl = "no-cache, max-age=0, must-revalidate";
    }
});
app.MapReverseProxy();
// Missing framework assets must remain 404, not be replaced with index.html (SRI failure).
app.MapFallback(async context =>
{
    if (context.Request.Path.StartsWithSegments("/_framework") || context.Request.Path.StartsWithSegments("/api") ||
        Path.HasExtension(context.Request.Path.Value))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    context.Response.ContentType = "text/html; charset=utf-8";
    context.Response.Headers.CacheControl = "no-store";
    await context.Response.SendFileAsync(Path.Combine(app.Environment.WebRootPath, "index.html"));
});
app.Run();
