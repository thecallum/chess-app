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

// One JSON object per log line outside development, so a log shipper can read the fields.
if (!builder.Environment.IsDevelopment()) builder.Logging.AddJsonConsole();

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
RegisterGateways(builder.Services);
RegisterUseCases(builder.Services);
RegisterScheduler(builder.Services);

var app = builder.Build();

app.UseForwardedHeaders();

// On unless Scheduler:Enabled is false. The API tests turn it off and run jobs themselves.
if (app.Configuration.GetValue("Scheduler:Enabled", true))
{
    // PreventOverlapping: if a run is still going when the next is due, that next run is skipped.
    app.Services.UseScheduler(scheduler =>
    {
        scheduler.Schedule<GameCleanupJob>()
            .Daily()
            .PreventOverlapping(nameof(GameCleanupJob));

        scheduler.Schedule<MatchQueuedPlayersJob>()
            .EveryFiveSeconds()
            .PreventOverlapping(nameof(MatchQueuedPlayersJob));
    });
}

app.UseNoStore();
app.UseCsrfProtection();
app.UseOriginCheck();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// Under /api so the frontend host can route to the backend.
app.MapHub<GameHub>("/api/hubs/game");
app.MapHub<QueueHub>("/api/hubs/queue");

app.Run();

static void RegisterGateways(IServiceCollection services)
{
    services.AddDbContext<ChessDbContext>((serviceProvider, options) =>
        options.UseNpgsql(serviceProvider.GetRequiredService<IConfiguration>().GetConnectionString("Default")
            ?? throw new InvalidOperationException("Missing connection string ConnectionStrings:Default.")));
    services.AddScoped<IGamesGateway, GamesGateway>();
    services.AddScoped<IDrawOffersGateway, DrawOffersGateway>();
    services.AddScoped<IQueueGateway, QueueGateway>();
    // Scoped: the board holds one position, so each request gets its own.
    services.AddScoped<IChessBoard, ChessBoardWrapper>();
    services.AddScoped<IChessEngine, ChessEngine>();
    services.AddSingleton<IGameNotifier, GameNotifier>();
    services.AddSingleton<IQueueNotifier, QueueNotifier>();
    services.AddSingleton<IQueuePresence, QueuePresence>();
    services.AddHostedService<DatabaseMigrator>();
    services.AddHostedService<QueueStartupCleaner>();
}

static void RegisterUseCases(IServiceCollection services)
{
    services.AddScoped<ICreateGameUseCase, CreateGameUseCase>();
    services.AddScoped<IJoinGameUseCase, JoinGameUseCase>();
    services.AddScoped<IGetGameUseCase, GetGameUseCase>();
    services.AddScoped<IGetMyGamesUseCase, GetMyGamesUseCase>();
    services.AddScoped<IConnectToGameUseCase, ConnectToGameUseCase>();
    services.AddScoped<ISendMoveUseCase, SendMoveUseCase>();
    services.AddScoped<IConfirmGameEndUseCase, ConfirmGameEndUseCase>();
    services.AddScoped<IEndTimedOutGamesUseCase, EndTimedOutGamesUseCase>();
    services.AddScoped<IEndStaleGamesUseCase, EndStaleGamesUseCase>();
    services.AddScoped<IJoinQueueUseCase, JoinQueueUseCase>();
    services.AddScoped<ILeaveQueueUseCase, LeaveQueueUseCase>();
    services.AddScoped<IGetQueueSizeUseCase, GetQueueSizeUseCase>();
    services.AddScoped<IMatchQueuedPlayersUseCase, MatchQueuedPlayersUseCase>();
    services.AddScoped<IResignUseCase, ResignUseCase>();
    services.AddScoped<IAbortGameUseCase, AbortGameUseCase>();
    services.AddScoped<IOfferDrawUseCase, OfferDrawUseCase>();
    services.AddScoped<IAcceptDrawUseCase, AcceptDrawUseCase>();
    services.AddScoped<IRejectDrawUseCase, RejectDrawUseCase>();
    services.AddScoped<IWithdrawDrawUseCase, WithdrawDrawUseCase>();
}

static void RegisterScheduler(IServiceCollection services)
{
    services.AddScheduler();
    services.AddTransient<GameCleanupJob>();
    services.AddTransient<MatchQueuedPlayersJob>();
}

// Lets the API tests start the app in-process.
public partial class Program;
