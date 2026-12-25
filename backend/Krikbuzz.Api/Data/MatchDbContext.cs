using Krikbuzz.Api.Models;
using Krikbuzz.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Krikbuzz.Api.Data;

public sealed class MatchDbContext(DbContextOptions<MatchDbContext> options) : DbContext(options)
{
    public DbSet<Match> Matches => Set<Match>();

    public DbSet<BallDelivery> Balls => Set<BallDelivery>();

    public DbSet<AppUser> Users => Set<AppUser>();

    public DbSet<Prediction> Predictions => Set<Prediction>();

    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();
    public DbSet<EmailOtp> EmailOtps => Set<EmailOtp>();

    public DbSet<FanPulseVote> FanPulseVotes => Set<FanPulseVote>();
    public DbSet<WebPushSubscription> WebPushSubscriptions => Set<WebPushSubscription>();

    public Task<Match?> LockMatchAsync(string matchId, CancellationToken cancellationToken) =>
        Matches.FromSqlInterpolated(
                $"SELECT * FROM \"Matches\" WHERE \"Id\" = {matchId} FOR UPDATE")
            .SingleOrDefaultAsync(cancellationToken);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AppUser>(entity =>
        {
            entity.HasKey(user => user.Id);
            entity.Property(user => user.Email).HasMaxLength(320).IsRequired();
            entity.Property(user => user.NormalizedEmail).HasMaxLength(320).IsRequired();
            entity.Property(user => user.Name).HasMaxLength(100).IsRequired();
            entity.Property(user => user.NormalizedName).HasMaxLength(100).IsRequired();
            entity.Property(user => user.PasswordHash).HasMaxLength(500).IsRequired();
            entity.Property(user => user.Role).HasMaxLength(24).IsRequired();
            entity.HasIndex(user => user.NormalizedEmail).IsUnique();
            entity.HasIndex(user => user.NormalizedName).IsUnique();
        });

        modelBuilder.Entity<Match>(entity =>
        {
            entity.HasKey(match => match.Id);
            entity.Property(match => match.Id).HasMaxLength(64);
            entity.Property(match => match.HomeTeam).HasMaxLength(100).IsRequired();
            entity.Property(match => match.AwayTeam).HasMaxLength(100).IsRequired();
            entity.Property(match => match.Status).HasMaxLength(24).IsRequired();
        });

        modelBuilder.Entity<BallDelivery>(entity =>
        {
            entity.HasKey(ball => new { ball.MatchId, ball.Seq });
            entity.HasOne<Match>()
                .WithMany()
                .HasForeignKey(ball => ball.MatchId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(ball => new { ball.MatchId, ball.Innings, ball.Over, ball.Seq });
            entity.Property(ball => ball.HomeTeam).HasMaxLength(100).IsRequired();
            entity.Property(ball => ball.AwayTeam).HasMaxLength(100).IsRequired();
            entity.Property(ball => ball.BatterName).HasMaxLength(100).HasDefaultValue("Arjun Mehta");
            entity.Property(ball => ball.NonStrikerName).HasMaxLength(100).HasDefaultValue("Rohan Verma");
            entity.Property(ball => ball.BowlerName).HasMaxLength(100).HasDefaultValue("Unrecorded bowler");
            entity.Property(ball => ball.DismissalType).HasMaxLength(24);
            entity.Property(ball => ball.DismissedBatterName).HasMaxLength(100);
            entity.Property(ball => ball.ExtraType).HasMaxLength(24);
            entity.Property(ball => ball.Commentary).HasMaxLength(500);
            entity.Property(ball => ball.CommentaryStatus)
                .HasMaxLength(16)
                .HasDefaultValue(BallCommentaryStatuses.Skipped);
            entity.Property(ball => ball.CommentaryAttempts).HasDefaultValue(0);
        });

        modelBuilder.Entity<Prediction>(entity =>
        {
            entity.HasKey(prediction => prediction.Id);
            entity.Property(prediction => prediction.MatchId).HasMaxLength(64).IsRequired();
            entity.Property(prediction => prediction.Market).HasMaxLength(32).IsRequired()
                .HasDefaultValue(PredictionMarkets.NextOver);
            entity.Property(prediction => prediction.Bucket).HasMaxLength(8).IsRequired();
            entity.Property(prediction => prediction.Selection).HasMaxLength(120).IsRequired()
                .HasDefaultValue(string.Empty);
            entity.Property(prediction => prediction.Result).HasMaxLength(120);
            entity.HasOne<Match>()
                .WithMany()
                .HasForeignKey(prediction => prediction.MatchId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<AppUser>()
                .WithMany()
                .HasForeignKey(prediction => prediction.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(prediction => new
            {
                prediction.MatchId,
                prediction.UserId,
                prediction.Market,
                prediction.Innings,
                prediction.Over
            }).IsUnique();
            entity.HasIndex(prediction => new
            {
                prediction.MatchId,
                prediction.Market,
                prediction.Innings,
                prediction.Over
            });
        });

        modelBuilder.Entity<ChatMessage>(entity =>
        {
            entity.HasKey(message => message.Id);
            entity.Property(message => message.MatchId).HasMaxLength(64).IsRequired();
            entity.Property(message => message.Text).HasMaxLength(1000).IsRequired();
            entity.Property(message => message.ModerationSource).HasMaxLength(24).IsRequired()
                .HasDefaultValue(ChatModerationSources.Ai);
            entity.HasOne<Match>()
                .WithMany()
                .HasForeignKey(message => message.MatchId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<AppUser>()
                .WithMany()
                .HasForeignKey(message => message.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(message => new { message.MatchId, message.CreatedAtUtc });
        });

        modelBuilder.Entity<FanPulseVote>(entity =>
        {
            entity.HasKey(vote => vote.Id);
            entity.Property(vote => vote.MatchId).HasMaxLength(64).IsRequired();
            entity.Property(vote => vote.PollId).HasMaxLength(100).IsRequired();
            entity.Property(vote => vote.Option).HasMaxLength(24).IsRequired();
            entity.HasOne<Match>()
                .WithMany()
                .HasForeignKey(vote => vote.MatchId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<AppUser>()
                .WithMany()
                .HasForeignKey(vote => vote.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(vote => new { vote.PollId, vote.UserId }).IsUnique();
            entity.HasIndex(vote => new { vote.MatchId, vote.PollId });
        });

        modelBuilder.Entity<WebPushSubscription>(entity =>
        {
            entity.HasKey(subscription => subscription.Id);
            entity.Property(subscription => subscription.MatchId).HasMaxLength(64).IsRequired();
            entity.Property(subscription => subscription.Endpoint).HasMaxLength(2048).IsRequired();
            entity.Property(subscription => subscription.P256dh).HasMaxLength(512).IsRequired();
            entity.Property(subscription => subscription.Auth).HasMaxLength(512).IsRequired();
            entity.HasOne<Match>()
                .WithMany()
                .HasForeignKey(subscription => subscription.MatchId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<AppUser>()
                .WithMany()
                .HasForeignKey(subscription => subscription.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(subscription => new
            {
                subscription.MatchId,
                subscription.UserId,
                subscription.Endpoint
            }).IsUnique();
        });

        modelBuilder.Entity<EmailOtp>(entity =>
        {
            entity.HasKey(otp => otp.Id);
            entity.Property(otp => otp.Purpose).HasMaxLength(32).IsRequired();
            entity.Property(otp => otp.DestinationEmail).HasMaxLength(320).IsRequired();
            entity.Property(otp => otp.CodeHash).HasMaxLength(64).IsRequired();
            entity.HasOne<AppUser>()
                .WithMany()
                .HasForeignKey(otp => otp.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(otp => new { otp.UserId, otp.Purpose });
            entity.HasIndex(otp => otp.ExpiresAtUtc);
        });
    }
}
