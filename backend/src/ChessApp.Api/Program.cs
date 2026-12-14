using System.Text.Json.Serialization;
using ChessApp.Api.Auth;
using ChessApp.Api.Gateways;
using ChessApp.Api.Gateways.Interfaces;
using ChessApp.Api.Hubs;
using ChessApp.Api.Middleware;
using ChessApp.Api.Scheduler;
using ChessApp.Api.UseCases;
using ChessApp.Api.UseCases.Interfaces;
using Coravel;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Behind the Caddy proxy the API sees plain HTTP, so trust its forwarded headers.
// Safe because only the proxy can reach the API's port.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddSignalR(options => options.KeepAliveInterval = TimeSpan.FromSeconds(5));

builder.Services.AddAuthentication(GuestAuthentication.Scheme)
    .AddScheme<AuthenticationSchemeOptions, GuestAuthenticationHandler>(GuestAuthentication.Scheme, null);
builder.Services.AddAuthorization();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDbContext<ChessDbContext>((services, options) =>
    options.UseNpgsql(services.GetRequiredService<IConfiguration>().GetConnectionString("Default")
        ?? throw new InvalidOperationException("Missing connection string ConnectionStrings:Default.")));
builder.Services.AddScoped<IGamesGateway, GamesGateway>();
builder.Services.AddScoped<IDrawOffersGateway, DrawOffersGateway>();
builder.Services.AddScoped<IQueueGateway, QueueGateway>();
// Scoped: the board holds one position, so each request gets its own.
builder.Services.AddScoped<IChessBoard, ChessBoardWrapper>();
builder.Services.AddScoped<IChessEngine, ChessEngine>();
builder.Services.AddSingleton<IGameNotifier, GameNotifier>();
builder.Services.AddSingleton<IQueueNotifier, QueueNotifier>();
builder.Services.AddHostedService<DatabaseMigrator>();
builder.Services.AddHostedService<QueueStartupCleaner>();
builder.Services.AddScoped<ICreateGameUseCase, CreateGameUseCase>();
builder.Services.AddScoped<IJoinGameUseCase, JoinGameUseCase>();
builder.Services.AddScoped<IGetGameUseCase, GetGameUseCase>();
builder.Services.AddScoped<IConnectToGameUseCase, ConnectToGameUseCase>();
builder.Services.AddScoped<ISendMoveUseCase, SendMoveUseCase>();
builder.Services.AddScoped<IConfirmGameEndUseCase, ConfirmGameEndUseCase>();
builder.Services.AddScoped<IEndTimedOutGamesUseCase, EndTimedOutGamesUseCase>();
builder.Services.AddScheduler();
builder.Services.AddTransient<EndTimedOutGamesJob>();
builder.Services.AddTransient<MatchQueuedPlayersJob>();
builder.Services.AddScoped<IJoinQueueUseCase, JoinQueueUseCase>();
builder.Services.AddScoped<ILeaveQueueUseCase, LeaveQueueUseCase>();
builder.Services.AddScoped<IGetQueueSizeUseCase, GetQueueSizeUseCase>();
builder.Services.AddScoped<IMatchQueuedPlayersUseCase, MatchQueuedPlayersUseCase>();
builder.Services.AddScoped<IResignUseCase, ResignUseCase>();
builder.Services.AddScoped<IOfferDrawUseCase, OfferDrawUseCase>();
builder.Services.AddScoped<IAcceptDrawUseCase, AcceptDrawUseCase>();
builder.Services.AddScoped<IRejectDrawUseCase, RejectDrawUseCase>();
builder.Services.AddScoped<IWithdrawDrawUseCase, WithdrawDrawUseCase>();

var app = builder.Build();

app.UseForwardedHeaders();

// On unless Scheduler:Enabled is false. The API tests turn it off and run jobs themselves.
if (app.Configuration.GetValue("Scheduler:Enabled", true))
{
    // PreventOverlapping: if a run is still going when the next is due, that next run is skipped.
    app.Services.UseScheduler(scheduler =>
    {
        scheduler.Schedule<EndTimedOutGamesJob>()
            .EveryFiveMinutes()
            .PreventOverlapping(nameof(EndTimedOutGamesJob));

        scheduler.Schedule<MatchQueuedPlayersJob>()
            .EveryFiveSeconds()
            .PreventOverlapping(nameof(MatchQueuedPlayersJob));
    });
}

app.UseNoStore();
app.UseCsrfProtection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// Under /api so the frontend host can route to the backend.
app.MapHub<GameHub>("/api/hubs/game");
app.MapHub<QueueHub>("/api/hubs/queue");

app.Run();

// Lets the API tests start the app in-process.
public partial class Program;
