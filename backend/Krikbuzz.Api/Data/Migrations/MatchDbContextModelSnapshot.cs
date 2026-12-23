using Krikbuzz.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Krikbuzz.Api.Data.Migrations;

[DbContext(typeof(MatchDbContext))]
public sealed class MatchDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
        modelBuilder
            .HasAnnotation("ProductVersion", "10.0.11")
            .HasAnnotation("Relational:MaxIdentifierLength", 63);

        modelBuilder.Entity("Krikbuzz.Api.Models.AppUser", entity =>
        {
            entity.Property<Guid>("Id").HasColumnType("uuid");
            entity.Property<DateTimeOffset>("CreatedAtUtc").HasColumnType("timestamp with time zone");
            entity.Property<string>("Email").IsRequired().HasMaxLength(320).HasColumnType("character varying(320)");
            entity.Property<string>("Name").IsRequired().HasMaxLength(100).HasColumnType("character varying(100)");
            entity.Property<string>("NormalizedEmail").IsRequired().HasMaxLength(320).HasColumnType("character varying(320)");
            entity.Property<string>("PasswordHash").IsRequired().HasMaxLength(500).HasColumnType("character varying(500)");
            entity.Property<string>("Role").IsRequired().HasMaxLength(24).HasColumnType("character varying(24)");
            entity.HasKey("Id");
            entity.HasIndex("NormalizedEmail").IsUnique();
            entity.ToTable("Users");
        });

        modelBuilder.Entity("Krikbuzz.Api.Models.BallDelivery", entity =>
        {
            entity.Property<int>("BallInOver").HasColumnType("integer");
            entity.Property<int>("BatterRuns").HasColumnType("integer");
            entity.Property<string>("Commentary").HasMaxLength(500).HasColumnType("character varying(500)");
            entity.Property<int>("DeliveryInOver").HasColumnType("integer");
            entity.Property<DateTimeOffset>("DeliveredAtUtc").HasColumnType("timestamp with time zone");
            entity.Property<int>("Extras").HasColumnType("integer");
            entity.Property<string>("ExtraType").HasMaxLength(24).HasColumnType("character varying(24)");
            entity.Property<int>("Innings").HasColumnType("integer");
            entity.Property<int>("Over").HasColumnType("integer");
            entity.Property<int>("Seq").HasColumnType("integer");
            entity.Property<bool>("LegalDelivery").HasColumnType("boolean");
            entity.Property<string>("MatchId").HasColumnType("character varying(64)");
            entity.Property<bool>("Wicket").HasColumnType("boolean");
            entity.HasKey("MatchId", "Seq");
            entity.HasIndex("MatchId", "Innings", "Over", "Seq");
            entity.ToTable("Balls");
        });

        modelBuilder.Entity("Krikbuzz.Api.Models.ChatMessage", entity =>
        {
            entity.Property<DateTimeOffset>("CreatedAtUtc").HasColumnType("timestamp with time zone");
            entity.Property<Guid>("Id").HasColumnType("uuid");
            entity.Property<string>("MatchId").IsRequired().HasMaxLength(64).HasColumnType("character varying(64)");
            entity.Property<string>("Text").IsRequired().HasMaxLength(1000).HasColumnType("character varying(1000)");
            entity.Property<Guid>("UserId").HasColumnType("uuid");
            entity.HasKey("Id");
            entity.HasIndex("MatchId", "CreatedAtUtc");
            entity.ToTable("ChatMessages");
        });

        modelBuilder.Entity("Krikbuzz.Api.Models.Match", entity =>
        {
            entity.Property<string>("Id").HasMaxLength(64).HasColumnType("character varying(64)");
            entity.Property<string>("AwayTeam").IsRequired().HasMaxLength(100).HasColumnType("character varying(100)");
            entity.Property<DateTimeOffset>("CreatedAtUtc").HasColumnType("timestamp with time zone");
            entity.Property<string>("HomeTeam").IsRequired().HasMaxLength(100).HasColumnType("character varying(100)");
            entity.Property<string>("Status").IsRequired().HasMaxLength(24).HasColumnType("character varying(24)");
            entity.HasKey("Id");
            entity.ToTable("Matches");
        });

        modelBuilder.Entity("Krikbuzz.Api.Models.Prediction", entity =>
        {
            entity.Property<int?>("ActualRuns").HasColumnType("integer");
            entity.Property<string>("Bucket").IsRequired().HasMaxLength(8).HasColumnType("character varying(8)");
            entity.Property<DateTimeOffset>("CreatedAtUtc").HasColumnType("timestamp with time zone");
            entity.Property<int>("Innings").HasColumnType("integer");
            entity.Property<string>("MatchId").IsRequired().HasMaxLength(64).HasColumnType("character varying(64)");
            entity.Property<int>("Over").HasColumnType("integer");
            entity.Property<int?>("PointsScored").HasColumnType("integer");
            entity.Property<DateTimeOffset?>("ScoredAtUtc").HasColumnType("timestamp with time zone");
            entity.Property<Guid>("Id").HasColumnType("uuid");
            entity.Property<Guid>("UserId").HasColumnType("uuid");
            entity.HasKey("Id");
            entity.HasIndex("MatchId", "Innings", "Over");
            entity.HasIndex("MatchId", "UserId", "Innings", "Over").IsUnique();
            entity.ToTable("Predictions");
        });

        modelBuilder.Entity("Krikbuzz.Api.Models.BallDelivery", entity =>
        {
            entity.HasOne("Krikbuzz.Api.Models.Match", null)
                .WithMany()
                .HasForeignKey("MatchId")
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired();
        });

        modelBuilder.Entity("Krikbuzz.Api.Models.Prediction", entity =>
        {
            entity.HasOne("Krikbuzz.Api.Models.Match", null)
                .WithMany()
                .HasForeignKey("MatchId")
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired();

            entity.HasOne("Krikbuzz.Api.Models.AppUser", null)
                .WithMany()
                .HasForeignKey("UserId")
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired();
        });

        modelBuilder.Entity("Krikbuzz.Api.Models.ChatMessage", entity =>
        {
            entity.HasOne("Krikbuzz.Api.Models.Match", null)
                .WithMany()
                .HasForeignKey("MatchId")
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired();

            entity.HasOne("Krikbuzz.Api.Models.AppUser", null)
                .WithMany()
                .HasForeignKey("UserId")
                .OnDelete(DeleteBehavior.Cascade)
                .IsRequired();
        });
    }
}
