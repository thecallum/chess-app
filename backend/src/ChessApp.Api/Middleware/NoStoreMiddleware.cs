namespace ChessApp.Api.Middleware;

// API responses depend on the guest cookie, so no proxy or browser may cache them.
public sealed class NoStoreMiddleware
{
    private readonly RequestDelegate _next;

    public NoStoreMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        context.Response.Headers.CacheControl = "no-store";

        await _next(context);
    }
}

public static class NoStoreMiddlewareExtensions
{
    public static IApplicationBuilder UseNoStore(this IApplicationBuilder app) =>
        app.UseMiddleware<NoStoreMiddleware>();
}
