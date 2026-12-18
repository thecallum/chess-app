using ChessApp.Api.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace ChessApp.Api.Tests.Middleware;

public class OriginCheckMiddlewareTests
{
    private const string Allowed = "https://chess.example.com";

    private bool _nextCalled;

    private OriginCheckMiddleware NewMiddleware(params string[] allowedOrigins)
    {
        var settings = allowedOrigins.Select((origin, index) =>
            new KeyValuePair<string, string?>($"AllowedOrigins:{index}", origin));
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        return new OriginCheckMiddleware(_ =>
        {
            _nextCalled = true;
            return Task.CompletedTask;
        }, configuration);
    }

    private static DefaultHttpContext NewContext(string path, string? origin = null)
    {
        var context = new DefaultHttpContext();
        context.Request.Path = path;
        if (origin is not null) context.Request.Headers.Origin = origin;
        return context;
    }

    [Theory]
    [InlineData("/api/hubs/game")]
    [InlineData("/api/hubs/game/negotiate")]
    [InlineData("/api/hubs/queue")]
    public async Task Invoke_WhenHubRequestHasAllowedOrigin_CallsNext(string path)
    {
        // Arrange
        var context = NewContext(path, Allowed);

        // Act
        await NewMiddleware(Allowed).InvokeAsync(context);

        // Assert
        Assert.True(_nextCalled);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
    }

    [Fact]
    public async Task Invoke_WhenOriginDiffersInCase_CallsNext()
    {
        // Arrange
        var context = NewContext("/api/hubs/game", "HTTPS://Chess.Example.com");

        // Act
        await NewMiddleware(Allowed).InvokeAsync(context);

        // Assert
        Assert.True(_nextCalled);
    }

    [Fact]
    public async Task Invoke_WhenOneOfSeveralOriginsMatches_CallsNext()
    {
        // Arrange
        var context = NewContext("/api/hubs/game", "http://localhost:5001");

        // Act
        await NewMiddleware(Allowed, "http://localhost:5001").InvokeAsync(context);

        // Assert
        Assert.True(_nextCalled);
    }

    [Theory]
    [InlineData("https://evil.example")]
    [InlineData("https://chess.example.com.evil.example")]
    [InlineData("https://other.example.com")]
    [InlineData("http://chess.example.com")]
    [InlineData("https://chess.example.com:8443")]
    [InlineData("https://chess.example.com/")]
    [InlineData("null")]
    public async Task Invoke_WhenHubRequestHasOtherOrigin_Returns403(string origin)
    {
        // Arrange
        var context = NewContext("/api/hubs/game", origin);

        // Act
        await NewMiddleware(Allowed).InvokeAsync(context);

        // Assert
        Assert.False(_nextCalled);
        Assert.Equal(StatusCodes.Status403Forbidden, context.Response.StatusCode);
    }

    [Fact]
    public async Task Invoke_WhenHubRequestHasNoOrigin_Returns403()
    {
        // Arrange
        var context = NewContext("/api/hubs/game");

        // Act
        await NewMiddleware(Allowed).InvokeAsync(context);

        // Assert
        Assert.False(_nextCalled);
        Assert.Equal(StatusCodes.Status403Forbidden, context.Response.StatusCode);
    }

    [Fact]
    public async Task Invoke_WhenNoOriginsAreConfigured_Returns403()
    {
        // Arrange
        var context = NewContext("/api/hubs/game", Allowed);

        // Act
        await NewMiddleware().InvokeAsync(context);

        // Assert
        Assert.False(_nextCalled);
        Assert.Equal(StatusCodes.Status403Forbidden, context.Response.StatusCode);
    }

    [Theory]
    [InlineData("/api/games")]
    [InlineData("/api/session")]
    [InlineData("/")]
    [InlineData("/health")]
    public async Task Invoke_WhenPathIsNotAHub_CallsNextWithoutOrigin(string path)
    {
        // Arrange
        var context = NewContext(path);

        // Act
        await NewMiddleware(Allowed).InvokeAsync(context);

        // Assert
        Assert.True(_nextCalled);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
    }
}
