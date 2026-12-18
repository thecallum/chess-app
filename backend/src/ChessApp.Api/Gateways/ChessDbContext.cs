using ChessApp.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ChessApp.Api.Gateways;

public sealed class ChessDbContext : DbContext
{
    public ChessDbContext(DbContextOptions<ChessDbContext> options) : base(options)
    {
    }

    public DbSet<Game> Games => Set<Game>();
    public DbSet<DrawOffer> DrawOffers => Set<DrawOffer>();
    public DbSet<QueueEntry> QueueEntries => Set<QueueEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Game>(game =>
        {
            game.HasKey(g => g.Id);
            game.Property(g => g.Id).ValueGeneratedNever();

            // The unique index is what makes invite-code clashes detectable.
            game.HasIndex(g => g.GameInviteCode).IsUnique();

            // For finding a player's games, whichever seat they are in.
            game.HasIndex(g => g.WhiteClientId);
            game.HasIndex(g => g.BlackClientId);

            game.Property(g => g.Status).HasConversion<string>().HasMaxLength(30);
            game.Property(g => g.Result).HasConversion<string>().HasMaxLength(30);

            // Get-only properties aren't mapped by convention, so list them.
            game.Property(g => g.CreatedAt);
            game.Property(g => g.WhiteTimeRemainingMs);
            game.Property(g => g.BlackTimeRemainingMs);

            game.Ignore(g => g.LatestDrawOffer);
        });

        modelBuilder.Entity<QueueEntry>(entry =>
        {
            entry.HasKey(e => e.Id);
            entry.Property(e => e.Id).ValueGeneratedOnAdd();

            // One row per player. This is what makes queueing twice detectable.
            entry.HasIndex(e => e.PlayerId).IsUnique();
        });

        modelBuilder.Entity<DrawOffer>(offer =>
        {
            offer.HasKey(o => o.Id);
            offer.Property(o => o.Id).ValueGeneratedNever();

            offer.Property(o => o.Status).HasConversion<string>().HasMaxLength(30);

            offer.HasOne<Game>().WithMany().HasForeignKey(o => o.GameId);

            // One pending offer per game. This is what makes two offers at once detectable.
            offer.HasIndex(o => o.GameId).IsUnique().HasFilter("\"Status\" = 'Pending'");
            offer.HasIndex(o => new { o.GameId, o.CreatedAt });
        });
    }
}
