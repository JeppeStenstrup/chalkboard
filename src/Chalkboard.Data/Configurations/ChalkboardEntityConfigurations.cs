using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chalkboard.Data.Configurations;

internal sealed class TeamConfiguration : IEntityTypeConfiguration<TeamEntity>
{
    public void Configure(EntityTypeBuilder<TeamEntity> builder)
    {
        builder.ToTable("Teams");
        builder.HasKey(x => x.TeamId);
        builder.Property(x => x.TeamId).ValueGeneratedNever();
        builder.Property(x => x.Abbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.FullName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Nickname).HasMaxLength(64).IsRequired();
        builder.Property(x => x.City).HasMaxLength(64).IsRequired();
        builder.Property(x => x.State).HasMaxLength(64).IsRequired();
        builder.Property(x => x.LogoUrl).HasMaxLength(300);
        builder.HasIndex(x => x.Abbreviation).IsUnique();
    }
}

internal sealed class PlayerConfiguration : IEntityTypeConfiguration<PlayerEntity>
{
    public void Configure(EntityTypeBuilder<PlayerEntity> builder)
    {
        builder.ToTable("Players");
        builder.HasKey(x => x.PlayerId);
        builder.Property(x => x.PlayerId).ValueGeneratedNever();
        builder.Property(x => x.FullName).HasMaxLength(120).IsRequired();
        builder.Property(x => x.TeamAbbreviation).HasMaxLength(8);
        builder.Property(x => x.FromYear).HasMaxLength(8);
        builder.Property(x => x.ToYear).HasMaxLength(8);
        builder.HasIndex(x => x.TeamId);
    }
}

internal sealed class ShotConfiguration : IEntityTypeConfiguration<ShotEntity>
{
    public void Configure(EntityTypeBuilder<ShotEntity> builder)
    {
        builder.ToTable("Shots");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Season).HasMaxLength(16).IsRequired();
        builder.Property(x => x.GameId).HasMaxLength(16).IsRequired();
        builder.Property(x => x.GameDate).HasMaxLength(16).IsRequired();
        builder.Property(x => x.PlayerName).HasMaxLength(120).IsRequired();
        builder.Property(x => x.ActionType).HasMaxLength(100).IsRequired();
        builder.Property(x => x.ShotType).HasMaxLength(40).IsRequired();
        builder.Property(x => x.ShotZoneBasic).HasMaxLength(64).IsRequired();
        builder.Property(x => x.ShotZoneArea).HasMaxLength(64).IsRequired();
        builder.Property(x => x.ShotZoneRange).HasMaxLength(64).IsRequired();
        builder.HasIndex(x => new { x.GameId, x.GameEventId }).IsUnique();
        builder.HasIndex(x => new { x.Season, x.TeamId });
        builder.HasIndex(x => new { x.Season, x.PlayerId });
    }
}

internal sealed class PlayTypeStatConfiguration : IEntityTypeConfiguration<PlayTypeStatEntity>
{
    public void Configure(EntityTypeBuilder<PlayTypeStatEntity> builder)
    {
        builder.ToTable("PlayTypeStats");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Season).HasMaxLength(16).IsRequired();
        builder.Property(x => x.SeasonType).HasMaxLength(32).IsRequired();
        builder.Property(x => x.EntityType).HasMaxLength(16).IsRequired();
        builder.Property(x => x.TeamAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.TeamName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.PlayerName).HasMaxLength(120);
        builder.Property(x => x.PlayType).HasMaxLength(40).IsRequired();
        builder.Property(x => x.TypeGrouping).HasMaxLength(24).IsRequired();
        builder.HasIndex(x => new { x.Season, x.EntityType, x.TeamAbbreviation, x.PlayType });
    }
}

internal sealed class GameConfiguration : IEntityTypeConfiguration<GameEntity>
{
    public void Configure(EntityTypeBuilder<GameEntity> builder)
    {
        builder.ToTable("Games");
        builder.HasKey(x => x.GameId);
        builder.Property(x => x.GameId).HasMaxLength(16);
        builder.Property(x => x.Season).HasMaxLength(16).IsRequired();
        builder.Property(x => x.SeasonType).HasMaxLength(32).IsRequired();
        builder.Property(x => x.GameDate).HasMaxLength(16).IsRequired();
        builder.Property(x => x.HomeTeamAbbreviation).HasMaxLength(8);
        builder.Property(x => x.AwayTeamAbbreviation).HasMaxLength(8);
        builder.Property(x => x.HighlightVideoUrl).HasMaxLength(256);
        builder.Property(x => x.HighlightVideoTitle).HasMaxLength(200);
        builder.HasIndex(x => x.GameDate);
    }
}

internal sealed class PlayByPlayEventConfiguration : IEntityTypeConfiguration<PlayByPlayEventEntity>
{
    public void Configure(EntityTypeBuilder<PlayByPlayEventEntity> builder)
    {
        builder.ToTable("PlayByPlayEvents");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.GameId).HasMaxLength(16).IsRequired();
        builder.Property(x => x.Clock).HasMaxLength(24).IsRequired();
        builder.Property(x => x.TeamAbbreviation).HasMaxLength(8);
        builder.Property(x => x.PlayerName).HasMaxLength(120);
        builder.Property(x => x.ActionType).HasMaxLength(64).IsRequired();
        builder.Property(x => x.SubType).HasMaxLength(64);
        builder.Property(x => x.Description).HasMaxLength(500).IsRequired();
        builder.Property(x => x.ShotResult).HasMaxLength(24);
        builder.HasIndex(x => new { x.GameId, x.ActionNumber }).IsUnique();
        builder.HasIndex(x => new { x.GameId, x.IsClutch });
        builder.HasOne(x => x.Game)
            .WithMany(g => g.Events)
            .HasForeignKey(x => x.GameId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class PlayDefinitionConfiguration : IEntityTypeConfiguration<PlayDefinitionEntity>
{
    public void Configure(EntityTypeBuilder<PlayDefinitionEntity> builder)
    {
        builder.ToTable("PlayDefinitions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Slug).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Category).HasMaxLength(48).IsRequired();
        builder.Property(x => x.Difficulty).HasMaxLength(24).IsRequired();
        builder.Property(x => x.Summary).HasMaxLength(500).IsRequired();
        builder.Property(x => x.SynergyPlayType).HasMaxLength(40);
        builder.Property(x => x.DefinitionJson).IsRequired();
        builder.HasIndex(x => x.Slug).IsUnique();
        builder.HasIndex(x => x.SynergyPlayType);
    }
}

internal sealed class QuizAttemptConfiguration : IEntityTypeConfiguration<QuizAttemptEntity>
{
    public void Configure(EntityTypeBuilder<QuizAttemptEntity> builder)
    {
        builder.ToTable("QuizAttempts");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.QuizMode).HasMaxLength(32).IsRequired();
        builder.Property(x => x.SelectedAnswer).HasMaxLength(120).IsRequired();
        builder.Property(x => x.CorrectAnswer).HasMaxLength(120).IsRequired();
        builder.HasIndex(x => new { x.PlayDefinitionId, x.AttemptedUtc });
        builder.HasIndex(x => new { x.UserId, x.PlayDefinitionId, x.AttemptedUtc });
        builder.HasOne(x => x.PlayDefinition)
            .WithMany(p => p.QuizAttempts)
            .HasForeignKey(x => x.PlayDefinitionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class PlayMasteryConfiguration : IEntityTypeConfiguration<PlayMasteryEntity>
{
    public void Configure(EntityTypeBuilder<PlayMasteryEntity> builder)
    {
        builder.ToTable("PlayMasteries");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.HasIndex(x => x.NextReviewUtc);
        builder.HasIndex(x => new { x.UserId, x.PlayDefinitionId }).IsUnique();
        builder.HasIndex(x => new { x.UserId, x.NextReviewUtc });
        builder.HasOne(x => x.PlayDefinition)
            .WithMany(p => p.Masteries)
            .HasForeignKey(x => x.PlayDefinitionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class PossessionTagConfiguration : IEntityTypeConfiguration<PossessionTagEntity>
{
    public void Configure(EntityTypeBuilder<PossessionTagEntity> builder)
    {
        builder.ToTable("PossessionTags");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.GameId).HasMaxLength(16).IsRequired();
        builder.Property(x => x.TagLabel).HasMaxLength(80).IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(1000).IsRequired();
        builder.HasIndex(x => new { x.GameId, x.ActionNumber });
        builder.HasIndex(x => new { x.UserId, x.GameId, x.ActionNumber });
        builder.HasOne(x => x.PlayDefinition)
            .WithMany()
            .HasForeignKey(x => x.PlayDefinitionId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class IngestedFileConfiguration : IEntityTypeConfiguration<IngestedFileEntity>
{
    public void Configure(EntityTypeBuilder<IngestedFileEntity> builder)
    {
        builder.ToTable("IngestedFiles");
        builder.HasKey(x => x.RelativePath);
        builder.Property(x => x.RelativePath).HasMaxLength(260);
        builder.Property(x => x.Dataset).HasMaxLength(32).IsRequired();
        builder.Property(x => x.Season).HasMaxLength(16).IsRequired();
        builder.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
    }
}

internal sealed class PlayerSeasonStatConfiguration : IEntityTypeConfiguration<PlayerSeasonStatEntity>
{
    public void Configure(EntityTypeBuilder<PlayerSeasonStatEntity> builder)
    {
        builder.ToTable("PlayerSeasonStats");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Season).HasMaxLength(16).IsRequired();
        builder.Property(x => x.SeasonType).HasMaxLength(32).IsRequired();
        builder.Property(x => x.PlayerName).HasMaxLength(120).IsRequired();
        builder.Property(x => x.TeamAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.Height).HasMaxLength(16);
        builder.Property(x => x.Weight).HasMaxLength(16);
        builder.Property(x => x.College).HasMaxLength(100);
        builder.Property(x => x.Country).HasMaxLength(64);
        builder.Property(x => x.DraftYear).HasMaxLength(16);
        builder.Property(x => x.DraftRound).HasMaxLength(16);
        builder.Property(x => x.DraftNumber).HasMaxLength(16);
        builder.HasIndex(x => new { x.Season, x.SeasonType, x.PlayerId }).IsUnique();
        builder.HasIndex(x => new { x.Season, x.TeamAbbreviation });
    }
}

internal sealed class PlayerGameLogConfiguration : IEntityTypeConfiguration<PlayerGameLogEntity>
{
    public void Configure(EntityTypeBuilder<PlayerGameLogEntity> builder)
    {
        builder.ToTable("PlayerGameLogs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Season).HasMaxLength(16).IsRequired();
        builder.Property(x => x.SeasonType).HasMaxLength(32).IsRequired();
        builder.Property(x => x.GameId).HasMaxLength(16).IsRequired();
        builder.Property(x => x.GameDate).HasMaxLength(16).IsRequired();
        builder.Property(x => x.Matchup).HasMaxLength(32).IsRequired();
        builder.Property(x => x.WinLoss).HasMaxLength(4);
        builder.Property(x => x.PlayerName).HasMaxLength(120).IsRequired();
        builder.Property(x => x.TeamAbbreviation).HasMaxLength(8).IsRequired();
        builder.HasIndex(x => new { x.GameId, x.PlayerId }).IsUnique();
        builder.HasIndex(x => new { x.Season, x.TeamAbbreviation });
        builder.HasIndex(x => new { x.Season, x.PlayerId });
        builder.HasIndex(x => new { x.Season, x.GameDate });
    }
}

internal sealed class UserSettingsConfiguration : IEntityTypeConfiguration<UserSettingsEntity>
{
    public void Configure(EntityTypeBuilder<UserSettingsEntity> builder)
    {
        builder.ToTable("UserSettings");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Property(x => x.FavoriteSport).HasMaxLength(8).IsRequired().HasDefaultValue("NBA");
        builder.Property(x => x.FavoriteTeamAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.FavoritePlayerIdsJson).HasMaxLength(4000).IsRequired();
        builder.Property(x => x.FavoriteNhlTeamAbbreviation).HasMaxLength(8).IsRequired().HasDefaultValue("NYR");
        builder.Property(x => x.FavoriteNhlPlayerIdsJson).HasMaxLength(4000).IsRequired().HasDefaultValue("[]");
        builder.Property(x => x.TimeZoneId).HasMaxLength(64).IsRequired().HasDefaultValue("America/New_York");
        builder.Property(x => x.Use24HourClock).HasDefaultValue(false);
        builder.Property(x => x.DateFormat).HasMaxLength(16).IsRequired().HasDefaultValue("ymd");
        builder.Property(x => x.TonightSlateLayout).HasMaxLength(32).IsRequired().HasDefaultValue("FavoriteSpotlight");
        builder.Property(x => x.Theme).HasMaxLength(16).IsRequired().HasDefaultValue("dark");

        builder.HasOne(x => x.User)
            .WithOne(u => u.Settings)
            .HasForeignKey<UserSettingsEntity>(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.UserId).IsUnique();
    }
}

internal sealed class ScheduledGameConfiguration : IEntityTypeConfiguration<ScheduledGameEntity>
{
    public void Configure(EntityTypeBuilder<ScheduledGameEntity> builder)
    {
        builder.ToTable("ScheduledGames");
        builder.HasKey(x => x.GameId);
        builder.Property(x => x.GameId).HasMaxLength(16);
        builder.Property(x => x.Season).HasMaxLength(16).IsRequired();
        builder.Property(x => x.GameDate).HasMaxLength(16).IsRequired();
        builder.Property(x => x.GameTimeUtc).HasMaxLength(32);
        builder.Property(x => x.StatusText).HasMaxLength(64).IsRequired();
        builder.Property(x => x.HomeTeamAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.AwayTeamAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.ArenaName).HasMaxLength(120);
        builder.Property(x => x.ArenaCity).HasMaxLength(80);
        builder.Property(x => x.Broadcaster).HasMaxLength(64);
        builder.HasIndex(x => new { x.Season, x.GameStatus, x.GameDate });
    }
}

internal sealed class PlayerInjuryConfiguration : IEntityTypeConfiguration<PlayerInjuryEntity>
{
    public void Configure(EntityTypeBuilder<PlayerInjuryEntity> builder)
    {
        builder.ToTable("PlayerInjuries");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.InjuryId).HasMaxLength(64).IsRequired();
        builder.Property(x => x.Season).HasMaxLength(16).IsRequired();
        builder.Property(x => x.TeamAbbreviation).HasMaxLength(8).IsRequired();
        builder.Property(x => x.TeamName).HasMaxLength(100).IsRequired();
        builder.Property(x => x.PlayerName).HasMaxLength(120).IsRequired();
        builder.Property(x => x.Position).HasMaxLength(16);
        builder.Property(x => x.Status).HasMaxLength(32).IsRequired();
        builder.Property(x => x.InjuryType).HasMaxLength(120);
        builder.Property(x => x.ReturnDate).HasMaxLength(32);
        builder.Property(x => x.ShortComment).HasMaxLength(1000);
        builder.Property(x => x.UpdatedUtc).HasMaxLength(32);
        builder.HasIndex(x => new { x.Season, x.TeamAbbreviation });
        builder.HasIndex(x => x.InjuryId);
    }
}

internal sealed class PlayerPassingStatConfiguration : IEntityTypeConfiguration<PlayerPassingStatEntity>
{
    public void Configure(EntityTypeBuilder<PlayerPassingStatEntity> builder)
    {
        builder.ToTable("PlayerPassingStats");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Season).HasMaxLength(16).IsRequired();
        builder.Property(x => x.SeasonType).HasMaxLength(32).IsRequired();
        builder.Property(x => x.PlayerName).HasMaxLength(120).IsRequired();
        builder.Property(x => x.TeamAbbreviation).HasMaxLength(8).IsRequired();
        builder.HasIndex(x => new { x.Season, x.SeasonType, x.PlayerId }).IsUnique();
        builder.HasIndex(x => new { x.Season, x.TeamAbbreviation });
    }
}
