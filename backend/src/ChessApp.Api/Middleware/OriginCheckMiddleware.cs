namespace ChessApp.Api.Middleware;

// Cross-site WebSocket protection: CORS doesn't apply to WebSockets and the guest
// cookie rides along, so a hub request must come from one of our own origins.
// A request with no Origin header is refused too, as browsers always send one.
public sealed class OriginCheckMiddleware
{
    private readonly RequestDelegate _next;
    private readonly HashSet<string> _allowedOrigins;

    public OriginCheckMiddleware(RequestDelegate next, IConfiguration configuration)
    {
        _next = next;
        var origins = configuration.GetSection("AllowedOrigins").Get<string[]>() ?? [];
        _allowedOrigins = new HashSet<string>(origins, StringComparer.OrdinalIgnoreCase);
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (IsHubPath(context.Request.Path) && !HasAllowedOrigin(context.Request))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        await _next(context);
    }

    private static bool IsHubPath(PathString path) =>
        path.StartsWithSegments("/api/hubs");

    private bool HasAllowedOrigin(HttpRequest request) =>
        request.Headers.TryGetValue("Origin", out var origin) && _allowedOrigins.Contains(origin.ToString());
}

public static class OriginCheckMiddlewareExtensions
{
    public static IApplicationBuilder UseOriginCheck(this IApplicationBuilder app) =>
        app.UseMiddleware<OriginCheckMiddleware>();
}
