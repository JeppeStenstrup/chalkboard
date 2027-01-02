namespace Chalkboard.Data.Entities;

public sealed class PlayDefinitionEntity
{
    public int Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Difficulty { get; set; } = "Intermediate";
    public string Summary { get; set; } = string.Empty;
    public string? SynergyPlayType { get; set; }
    public string DefinitionJson { get; set; } = string.Empty;
    public DateTime UpdatedUtc { get; set; }

    public List<PlayMasteryEntity> Masteries { get; set; } = [];
    public List<QuizAttemptEntity> QuizAttempts { get; set; } = [];
}

public sealed class QuizAttemptEntity
{
    public long Id { get; set; }
    public int? UserId { get; set; }
    public int PlayDefinitionId { get; set; }
    public string QuizMode { get; set; } = string.Empty;
    public bool IsCorrect { get; set; }
    public string SelectedAnswer { get; set; } = string.Empty;
    public string CorrectAnswer { get; set; } = string.Empty;
    public int? ResponseTimeMs { get; set; }
    public DateTime AttemptedUtc { get; set; }

    public PlayDefinitionEntity? PlayDefinition { get; set; }
    public UserAccountEntity? User { get; set; }
}

public sealed class PlayMasteryEntity
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int PlayDefinitionId { get; set; }
    public int TotalAttempts { get; set; }
    public int CorrectAttempts { get; set; }
    public int Streak { get; set; }
    public double EaseFactor { get; set; } = 2.5;
    public int IntervalDays { get; set; }
    public DateTime? LastReviewedUtc { get; set; }
    public DateTime? NextReviewUtc { get; set; }

    public PlayDefinitionEntity? PlayDefinition { get; set; }
    public UserAccountEntity? User { get; set; }
}

public sealed class PossessionTagEntity
{
    public long Id { get; set; }
    public int? UserId { get; set; }
    public string GameId { get; set; } = string.Empty;
    public int ActionNumber { get; set; }
    public int? PlayDefinitionId { get; set; }
    public string TagLabel { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public DateTime CreatedUtc { get; set; }

    public PlayDefinitionEntity? PlayDefinition { get; set; }
    public UserAccountEntity? User { get; set; }
}

public sealed class IngestedFileEntity
{
    public string RelativePath { get; set; } = string.Empty;
    public string Dataset { get; set; } = string.Empty;
    public string Season { get; set; } = string.Empty;
    public string Sha256 { get; set; } = string.Empty;
    public int RecordCount { get; set; }
    public DateTime IngestedUtc { get; set; }
}

public sealed class UserSettingsEntity
{
    public int Id { get; set; }
    public int? UserId { get; set; }
    public string FavoriteSport { get; set; } = "NBA";
    public string FavoriteTeamAbbreviation { get; set; } = string.Empty;
    public string FavoritePlayerIdsJson { get; set; } = "[]";
    public string FavoriteNhlTeamAbbreviation { get; set; } = string.Empty;
    public string FavoriteNhlPlayerIdsJson { get; set; } = "[]";
    public bool Use24HourClock { get; set; }
    public string TimeZoneId { get; set; } = "America/New_York";
    public string DateFormat { get; set; } = "ymd";
    public string TonightSlateLayout { get; set; } = "FavoriteSpotlight";
    public string Theme { get; set; } = "dark";
    public DateTime UpdatedUtc { get; set; }

    public UserAccountEntity? User { get; set; }
}
