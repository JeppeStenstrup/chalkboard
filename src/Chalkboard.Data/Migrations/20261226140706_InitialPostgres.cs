using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Chalkboard.Data.Migrations;

/// <inheritdoc />
public partial class _20261226140706_InitialPostgres : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "GamePredictionSnapshots",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Sport = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                Season = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                GameId = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                GameDate = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                AwayTeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                HomeTeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                CapturedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                HomeWinProbabilityPct = table.Column<double>(type: "double precision", nullable: false),
                AwayWinProbabilityPct = table.Column<double>(type: "double precision", nullable: false),
                ProjectedHomeMargin = table.Column<double>(type: "double precision", nullable: false),
                MarginUnit = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                ConfidenceLabel = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                FavoredTeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                VolatilityScore = table.Column<double>(type: "double precision", nullable: false),
                VolatilityLabel = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                DnaClashHomeDelta = table.Column<double>(type: "double precision", nullable: false),
                PredictionJson = table.Column<string>(type: "text", nullable: false),
                KeysJson = table.Column<string>(type: "text", nullable: false),
                AwayDnaJson = table.Column<string>(type: "text", nullable: false),
                HomeDnaJson = table.Column<string>(type: "text", nullable: false),
                IsGraded = table.Column<bool>(type: "boolean", nullable: false),
                ActualAwayScore = table.Column<int>(type: "integer", nullable: true),
                ActualHomeScore = table.Column<int>(type: "integer", nullable: true),
                PredictionCorrect = table.Column<bool>(type: "boolean", nullable: true),
                WasUpset = table.Column<bool>(type: "boolean", nullable: true),
                GradedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_GamePredictionSnapshots", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Games",
            columns: table => new
            {
                GameId = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Season = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                SeasonType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                GameDate = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                HomeTeamId = table.Column<int>(type: "integer", nullable: true),
                HomeTeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                HomeScore = table.Column<int>(type: "integer", nullable: true),
                AwayTeamId = table.Column<int>(type: "integer", nullable: true),
                AwayTeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                AwayScore = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Games", x => x.GameId);
            });

        migrationBuilder.CreateTable(
            name: "IngestedFiles",
            columns: table => new
            {
                RelativePath = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                Dataset = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Season = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                RecordCount = table.Column<int>(type: "integer", nullable: false),
                IngestedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_IngestedFiles", x => x.RelativePath);
            });

        migrationBuilder.CreateTable(
            name: "NbaTeamDnaStats",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Season = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                SeasonType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                TeamId = table.Column<int>(type: "integer", nullable: false),
                TeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                TeamName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                GamesPlayed = table.Column<int>(type: "integer", nullable: false),
                Wins = table.Column<int>(type: "integer", nullable: false),
                Losses = table.Column<int>(type: "integer", nullable: false),
                OffRating = table.Column<double>(type: "double precision", nullable: true),
                DefRating = table.Column<double>(type: "double precision", nullable: true),
                NetRating = table.Column<double>(type: "double precision", nullable: true),
                Pace = table.Column<double>(type: "double precision", nullable: true),
                EfgPct = table.Column<double>(type: "double precision", nullable: true),
                TsPct = table.Column<double>(type: "double precision", nullable: true),
                AstPct = table.Column<double>(type: "double precision", nullable: true),
                OrebPct = table.Column<double>(type: "double precision", nullable: true),
                DrebPct = table.Column<double>(type: "double precision", nullable: true),
                TovPct = table.Column<double>(type: "double precision", nullable: true),
                PtsPerGame = table.Column<double>(type: "double precision", nullable: true),
                Fg3aRatePct = table.Column<double>(type: "double precision", nullable: true),
                Fg3Pct = table.Column<double>(type: "double precision", nullable: true),
                FtRatePct = table.Column<double>(type: "double precision", nullable: true),
                StlPerGame = table.Column<double>(type: "double precision", nullable: true),
                BlkPerGame = table.Column<double>(type: "double precision", nullable: true),
                OppPtsPerGame = table.Column<double>(type: "double precision", nullable: true),
                OppEfgPct = table.Column<double>(type: "double precision", nullable: true),
                OppFg3aRatePct = table.Column<double>(type: "double precision", nullable: true),
                OppFg3Pct = table.Column<double>(type: "double precision", nullable: true),
                OppFtRatePct = table.Column<double>(type: "double precision", nullable: true),
                OppTovPerGame = table.Column<double>(type: "double precision", nullable: true),
                OppOrebPerGame = table.Column<double>(type: "double precision", nullable: true),
                OffRimFreqPct = table.Column<double>(type: "double precision", nullable: true),
                OffRimFgPct = table.Column<double>(type: "double precision", nullable: true),
                OffPaintNonRaFreqPct = table.Column<double>(type: "double precision", nullable: true),
                OffPaintNonRaFgPct = table.Column<double>(type: "double precision", nullable: true),
                OffMidFreqPct = table.Column<double>(type: "double precision", nullable: true),
                OffMidFgPct = table.Column<double>(type: "double precision", nullable: true),
                OffCorner3FreqPct = table.Column<double>(type: "double precision", nullable: true),
                OffCorner3FgPct = table.Column<double>(type: "double precision", nullable: true),
                OffAtb3FreqPct = table.Column<double>(type: "double precision", nullable: true),
                OffAtb3FgPct = table.Column<double>(type: "double precision", nullable: true),
                OppRimFreqPct = table.Column<double>(type: "double precision", nullable: true),
                OppRimFgPct = table.Column<double>(type: "double precision", nullable: true),
                OppPaintNonRaFreqPct = table.Column<double>(type: "double precision", nullable: true),
                OppPaintNonRaFgPct = table.Column<double>(type: "double precision", nullable: true),
                OppMidFreqPct = table.Column<double>(type: "double precision", nullable: true),
                OppMidFgPct = table.Column<double>(type: "double precision", nullable: true),
                OppCorner3FreqPct = table.Column<double>(type: "double precision", nullable: true),
                OppCorner3FgPct = table.Column<double>(type: "double precision", nullable: true),
                OppAtb3FreqPct = table.Column<double>(type: "double precision", nullable: true),
                OppAtb3FgPct = table.Column<double>(type: "double precision", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NbaTeamDnaStats", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "NhlGames",
            columns: table => new
            {
                GameId = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Season = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                GameType = table.Column<int>(type: "integer", nullable: false),
                GameDate = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                GameTimeUtc = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                GameStatus = table.Column<int>(type: "integer", nullable: false),
                StatusText = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                HomeTeamId = table.Column<int>(type: "integer", nullable: true),
                HomeTeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                HomeScore = table.Column<int>(type: "integer", nullable: true),
                AwayTeamId = table.Column<int>(type: "integer", nullable: true),
                AwayTeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                AwayScore = table.Column<int>(type: "integer", nullable: true),
                ArenaName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                Broadcaster = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                LastPeriodType = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NhlGames", x => x.GameId);
            });

        migrationBuilder.CreateTable(
            name: "NhlGoalieSeasonStats",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Season = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                SeasonType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                PlayerId = table.Column<int>(type: "integer", nullable: false),
                PlayerName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                TeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                GamesPlayed = table.Column<int>(type: "integer", nullable: false),
                GamesStarted = table.Column<int>(type: "integer", nullable: false),
                Wins = table.Column<int>(type: "integer", nullable: false),
                Losses = table.Column<int>(type: "integer", nullable: false),
                OtLosses = table.Column<int>(type: "integer", nullable: false),
                GoalsAgainstAvg = table.Column<double>(type: "double precision", nullable: true),
                SavePct = table.Column<double>(type: "double precision", nullable: true),
                ShotsAgainst = table.Column<int>(type: "integer", nullable: false),
                Saves = table.Column<int>(type: "integer", nullable: false),
                GoalsAgainst = table.Column<int>(type: "integer", nullable: false),
                Shutouts = table.Column<int>(type: "integer", nullable: false),
                ToiSeconds = table.Column<int>(type: "integer", nullable: false),
                HeadshotUrl = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NhlGoalieSeasonStats", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "NhlGoalReplays",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Season = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                GameId = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                EventId = table.Column<int>(type: "integer", nullable: false),
                Period = table.Column<int>(type: "integer", nullable: false),
                TimeInPeriod = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                TeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                ScorerPlayerId = table.Column<int>(type: "integer", nullable: true),
                ScorerName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                HomeTeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                AwayTeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                FrameCount = table.Column<int>(type: "integer", nullable: false),
                FramesJson = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NhlGoalReplays", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "NhlPlayByPlayEvents",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                GameId = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                EventId = table.Column<int>(type: "integer", nullable: false),
                Period = table.Column<int>(type: "integer", nullable: false),
                TimeInPeriod = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                TimeRemaining = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                SecondsRemaining = table.Column<double>(type: "double precision", nullable: true),
                SituationCode = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                TeamId = table.Column<int>(type: "integer", nullable: true),
                TeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                PlayerId = table.Column<int>(type: "integer", nullable: true),
                PlayerName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                Assist1PlayerId = table.Column<int>(type: "integer", nullable: true),
                Assist1PlayerName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                Assist2PlayerId = table.Column<int>(type: "integer", nullable: true),
                Assist2PlayerName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                GoalieId = table.Column<int>(type: "integer", nullable: true),
                EventType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                ShotType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                ZoneCode = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                XCoord = table.Column<int>(type: "integer", nullable: true),
                YCoord = table.Column<int>(type: "integer", nullable: true),
                ScoreHome = table.Column<int>(type: "integer", nullable: false),
                ScoreAway = table.Column<int>(type: "integer", nullable: false),
                Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                HasGoalReplay = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NhlPlayByPlayEvents", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "NhlPlayers",
            columns: table => new
            {
                PlayerId = table.Column<int>(type: "integer", nullable: false),
                FullName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                TeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                Position = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                SweaterNumber = table.Column<int>(type: "integer", nullable: true),
                ShootsCatches = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: true),
                HeightIn = table.Column<int>(type: "integer", nullable: true),
                WeightLb = table.Column<int>(type: "integer", nullable: true),
                BirthCountry = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                HeadshotUrl = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NhlPlayers", x => x.PlayerId);
            });

        migrationBuilder.CreateTable(
            name: "NhlShifts",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                GameId = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                PlayerId = table.Column<int>(type: "integer", nullable: false),
                PlayerName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                TeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                Period = table.Column<int>(type: "integer", nullable: false),
                ShiftNumber = table.Column<int>(type: "integer", nullable: false),
                StartTime = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                EndTime = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                StartSeconds = table.Column<int>(type: "integer", nullable: false),
                EndSeconds = table.Column<int>(type: "integer", nullable: false),
                DurationSeconds = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NhlShifts", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "NhlShots",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Season = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                GameId = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                EventId = table.Column<int>(type: "integer", nullable: false),
                GameDate = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Period = table.Column<int>(type: "integer", nullable: false),
                TimeInPeriod = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                TeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                PlayerId = table.Column<int>(type: "integer", nullable: false),
                PlayerName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                GoalieId = table.Column<int>(type: "integer", nullable: true),
                GoalieName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                EventType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                ShotType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                ZoneCode = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                SituationCode = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                XCoord = table.Column<int>(type: "integer", nullable: false),
                YCoord = table.Column<int>(type: "integer", nullable: false),
                IsGoal = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NhlShots", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "NhlSkaterSeasonStats",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Season = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                SeasonType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                PlayerId = table.Column<int>(type: "integer", nullable: false),
                PlayerName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                TeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                Position = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                GamesPlayed = table.Column<int>(type: "integer", nullable: false),
                Goals = table.Column<int>(type: "integer", nullable: false),
                Assists = table.Column<int>(type: "integer", nullable: false),
                Points = table.Column<int>(type: "integer", nullable: false),
                PlusMinus = table.Column<int>(type: "integer", nullable: false),
                PenaltyMinutes = table.Column<int>(type: "integer", nullable: false),
                PowerPlayGoals = table.Column<int>(type: "integer", nullable: false),
                ShorthandedGoals = table.Column<int>(type: "integer", nullable: false),
                GameWinningGoals = table.Column<int>(type: "integer", nullable: false),
                OvertimeGoals = table.Column<int>(type: "integer", nullable: false),
                Shots = table.Column<int>(type: "integer", nullable: false),
                ShootingPct = table.Column<double>(type: "double precision", nullable: true),
                AvgToiSeconds = table.Column<double>(type: "double precision", nullable: true),
                AvgShiftsPerGame = table.Column<double>(type: "double precision", nullable: true),
                FaceoffWinPct = table.Column<double>(type: "double precision", nullable: true),
                HeadshotUrl = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NhlSkaterSeasonStats", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "NhlTeams",
            columns: table => new
            {
                Abbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                FullName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Nickname = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                City = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Conference = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Division = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                GamesPlayed = table.Column<int>(type: "integer", nullable: false),
                Wins = table.Column<int>(type: "integer", nullable: false),
                Losses = table.Column<int>(type: "integer", nullable: false),
                OtLosses = table.Column<int>(type: "integer", nullable: false),
                Points = table.Column<int>(type: "integer", nullable: false),
                PointPct = table.Column<double>(type: "double precision", nullable: true),
                GoalsFor = table.Column<int>(type: "integer", nullable: false),
                GoalsAgainst = table.Column<int>(type: "integer", nullable: false),
                GoalDiff = table.Column<int>(type: "integer", nullable: false),
                L10Wins = table.Column<int>(type: "integer", nullable: false),
                L10Losses = table.Column<int>(type: "integer", nullable: false),
                L10OtLosses = table.Column<int>(type: "integer", nullable: false),
                StreakCode = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                StreakCount = table.Column<int>(type: "integer", nullable: false),
                ConferenceRank = table.Column<int>(type: "integer", nullable: false),
                DivisionRank = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NhlTeams", x => x.Abbreviation);
            });

        migrationBuilder.CreateTable(
            name: "PlayDefinitions",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Slug = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                Category = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                Difficulty = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                Summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                SynergyPlayType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                DefinitionJson = table.Column<string>(type: "text", nullable: false),
                UpdatedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlayDefinitions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PlayerGameLogs",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Season = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                SeasonType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                GameId = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                GameDate = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Matchup = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                WinLoss = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: true),
                PlayerId = table.Column<int>(type: "integer", nullable: false),
                PlayerName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                TeamId = table.Column<int>(type: "integer", nullable: true),
                TeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                Minutes = table.Column<double>(type: "double precision", nullable: false),
                Fgm = table.Column<int>(type: "integer", nullable: false),
                Fga = table.Column<int>(type: "integer", nullable: false),
                Fg3m = table.Column<int>(type: "integer", nullable: false),
                Fg3a = table.Column<int>(type: "integer", nullable: false),
                Ftm = table.Column<int>(type: "integer", nullable: false),
                Fta = table.Column<int>(type: "integer", nullable: false),
                Oreb = table.Column<int>(type: "integer", nullable: false),
                Dreb = table.Column<int>(type: "integer", nullable: false),
                Reb = table.Column<int>(type: "integer", nullable: false),
                Ast = table.Column<int>(type: "integer", nullable: false),
                Tov = table.Column<int>(type: "integer", nullable: false),
                Stl = table.Column<int>(type: "integer", nullable: false),
                Blk = table.Column<int>(type: "integer", nullable: false),
                Pf = table.Column<int>(type: "integer", nullable: false),
                Pts = table.Column<int>(type: "integer", nullable: false),
                PlusMinus = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlayerGameLogs", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PlayerInjuries",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                InjuryId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Season = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                TeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                TeamName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                PlayerName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                Position = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                InjuryType = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                ReturnDate = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                ShortComment = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                UpdatedUtc = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                IngestedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlayerInjuries", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PlayerPassingStats",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Season = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                SeasonType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                PlayerId = table.Column<int>(type: "integer", nullable: false),
                PlayerName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                TeamId = table.Column<int>(type: "integer", nullable: true),
                TeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                GamesPlayed = table.Column<int>(type: "integer", nullable: false),
                PassesMade = table.Column<double>(type: "double precision", nullable: true),
                PassesReceived = table.Column<double>(type: "double precision", nullable: true),
                Ast = table.Column<double>(type: "double precision", nullable: true),
                SecondaryAst = table.Column<double>(type: "double precision", nullable: true),
                PotentialAst = table.Column<double>(type: "double precision", nullable: true),
                AstPointsCreated = table.Column<double>(type: "double precision", nullable: true),
                AstAdj = table.Column<double>(type: "double precision", nullable: true),
                AstToPassPct = table.Column<double>(type: "double precision", nullable: true),
                AstToPassPctAdj = table.Column<double>(type: "double precision", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlayerPassingStats", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Players",
            columns: table => new
            {
                PlayerId = table.Column<int>(type: "integer", nullable: false),
                FullName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                TeamId = table.Column<int>(type: "integer", nullable: true),
                TeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                IsActive = table.Column<bool>(type: "boolean", nullable: false),
                FromYear = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                ToYear = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Players", x => x.PlayerId);
            });

        migrationBuilder.CreateTable(
            name: "PlayerSeasonStats",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Season = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                SeasonType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                PlayerId = table.Column<int>(type: "integer", nullable: false),
                PlayerName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                TeamId = table.Column<int>(type: "integer", nullable: true),
                TeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                Age = table.Column<double>(type: "double precision", nullable: true),
                GamesPlayed = table.Column<int>(type: "integer", nullable: false),
                Wins = table.Column<int>(type: "integer", nullable: false),
                Losses = table.Column<int>(type: "integer", nullable: false),
                WinPct = table.Column<double>(type: "double precision", nullable: true),
                MinutesPerGame = table.Column<double>(type: "double precision", nullable: false),
                Fgm = table.Column<double>(type: "double precision", nullable: false),
                Fga = table.Column<double>(type: "double precision", nullable: false),
                FgPct = table.Column<double>(type: "double precision", nullable: true),
                Fg3m = table.Column<double>(type: "double precision", nullable: false),
                Fg3a = table.Column<double>(type: "double precision", nullable: false),
                Fg3Pct = table.Column<double>(type: "double precision", nullable: true),
                Ftm = table.Column<double>(type: "double precision", nullable: false),
                Fta = table.Column<double>(type: "double precision", nullable: false),
                FtPct = table.Column<double>(type: "double precision", nullable: true),
                Oreb = table.Column<double>(type: "double precision", nullable: false),
                Dreb = table.Column<double>(type: "double precision", nullable: false),
                Reb = table.Column<double>(type: "double precision", nullable: false),
                Ast = table.Column<double>(type: "double precision", nullable: false),
                Tov = table.Column<double>(type: "double precision", nullable: false),
                Stl = table.Column<double>(type: "double precision", nullable: false),
                Blk = table.Column<double>(type: "double precision", nullable: false),
                Pf = table.Column<double>(type: "double precision", nullable: false),
                Pts = table.Column<double>(type: "double precision", nullable: false),
                PlusMinus = table.Column<double>(type: "double precision", nullable: false),
                DoubleDoubles = table.Column<int>(type: "integer", nullable: false),
                TripleDoubles = table.Column<int>(type: "integer", nullable: false),
                OffRating = table.Column<double>(type: "double precision", nullable: true),
                DefRating = table.Column<double>(type: "double precision", nullable: true),
                NetRating = table.Column<double>(type: "double precision", nullable: true),
                AstPct = table.Column<double>(type: "double precision", nullable: true),
                AstToRatio = table.Column<double>(type: "double precision", nullable: true),
                RebPct = table.Column<double>(type: "double precision", nullable: true),
                EfgPct = table.Column<double>(type: "double precision", nullable: true),
                TsPct = table.Column<double>(type: "double precision", nullable: true),
                UsgPct = table.Column<double>(type: "double precision", nullable: true),
                Pace = table.Column<double>(type: "double precision", nullable: true),
                Pie = table.Column<double>(type: "double precision", nullable: true),
                ClutchGp = table.Column<int>(type: "integer", nullable: true),
                ClutchMin = table.Column<double>(type: "double precision", nullable: true),
                ClutchPts = table.Column<double>(type: "double precision", nullable: true),
                ClutchFgPct = table.Column<double>(type: "double precision", nullable: true),
                ClutchFg3Pct = table.Column<double>(type: "double precision", nullable: true),
                ClutchPlusMinus = table.Column<double>(type: "double precision", nullable: true),
                Height = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                Weight = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                College = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                Country = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                DraftYear = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                DraftRound = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                DraftNumber = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlayerSeasonStats", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PlayTypeStats",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Season = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                SeasonType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                EntityType = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                TeamId = table.Column<int>(type: "integer", nullable: true),
                TeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                TeamName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                PlayerId = table.Column<int>(type: "integer", nullable: true),
                PlayerName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                PlayType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                TypeGrouping = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                GamesPlayed = table.Column<int>(type: "integer", nullable: false),
                PossessionsPerGame = table.Column<double>(type: "double precision", nullable: true),
                FrequencyPct = table.Column<double>(type: "double precision", nullable: true),
                PointsPerPossession = table.Column<double>(type: "double precision", nullable: true),
                FgPct = table.Column<double>(type: "double precision", nullable: true),
                EfgPct = table.Column<double>(type: "double precision", nullable: true),
                PointsPerGame = table.Column<double>(type: "double precision", nullable: true),
                Percentile = table.Column<double>(type: "double precision", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlayTypeStats", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ScheduledGames",
            columns: table => new
            {
                GameId = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Season = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                GameDate = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                GameTimeUtc = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                GameStatus = table.Column<int>(type: "integer", nullable: false),
                StatusText = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                HomeTeamId = table.Column<int>(type: "integer", nullable: true),
                HomeTeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                AwayTeamId = table.Column<int>(type: "integer", nullable: true),
                AwayTeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                ArenaName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                ArenaCity = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                Broadcaster = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ScheduledGames", x => x.GameId);
            });

        migrationBuilder.CreateTable(
            name: "ScraperRuns",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Sport = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                TriggerType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Jobs = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                UsedProxy = table.Column<bool>(type: "boolean", nullable: false),
                StartedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                FinishedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                DurationSeconds = table.Column<double>(type: "double precision", nullable: true),
                FilesIngested = table.Column<int>(type: "integer", nullable: false),
                RecordsUpserted = table.Column<int>(type: "integer", nullable: false),
                ErrorMessage = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                LogTail = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ScraperRuns", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "ScraperScheduleStates",
            columns: table => new
            {
                Sport = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                IsAutoSchedulePaused = table.Column<bool>(type: "boolean", nullable: false),
                IsRunning = table.Column<bool>(type: "boolean", nullable: false),
                CurrentJobLabel = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                LastHeartbeatUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                LastSuccessUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                LastErrorUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                LastErrorMessage = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                NextRunUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                NextRunLabel = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                NextRunJobs = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                UpcomingWavesJson = table.Column<string>(type: "text", nullable: false),
                UpdatedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ScraperScheduleStates", x => x.Sport);
            });

        migrationBuilder.CreateTable(
            name: "Shots",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Season = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                GameId = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                GameEventId = table.Column<int>(type: "integer", nullable: false),
                GameDate = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                PlayerId = table.Column<int>(type: "integer", nullable: false),
                PlayerName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                TeamId = table.Column<int>(type: "integer", nullable: false),
                Period = table.Column<int>(type: "integer", nullable: false),
                MinutesRemaining = table.Column<int>(type: "integer", nullable: false),
                SecondsRemaining = table.Column<int>(type: "integer", nullable: false),
                ActionType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                ShotType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                ShotZoneBasic = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                ShotZoneArea = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                ShotZoneRange = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                ShotDistance = table.Column<int>(type: "integer", nullable: false),
                LocX = table.Column<int>(type: "integer", nullable: false),
                LocY = table.Column<int>(type: "integer", nullable: false),
                Made = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Shots", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "TeamDnaSnapshots",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Sport = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                Season = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                TeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                TeamFullName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                SnapshotDate = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                SummaryTagline = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                VolatilityScore = table.Column<double>(type: "double precision", nullable: false),
                VolatilityLabel = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                ArchetypesJson = table.Column<string>(type: "text", nullable: false),
                AxesJson = table.Column<string>(type: "text", nullable: false),
                CapturedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TeamDnaSnapshots", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Teams",
            columns: table => new
            {
                TeamId = table.Column<int>(type: "integer", nullable: false),
                Abbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                FullName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Nickname = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                City = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                State = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                YearFounded = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Teams", x => x.TeamId);
            });

        migrationBuilder.CreateTable(
            name: "UserSettings",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                FavoriteSport = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false, defaultValue: "NBA"),
                FavoriteTeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                FavoritePlayerIdsJson = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                FavoriteNhlTeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false, defaultValue: "NYR"),
                FavoriteNhlPlayerIdsJson = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false, defaultValue: "[]"),
                Use24HourClock = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                TimeZoneId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, defaultValue: "America/New_York"),
                TonightSlateLayout = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false, defaultValue: "FavoriteSpotlight"),
                UpdatedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserSettings", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PlayByPlayEvents",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                GameId = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                ActionNumber = table.Column<int>(type: "integer", nullable: false),
                Period = table.Column<int>(type: "integer", nullable: false),
                Clock = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                SecondsRemaining = table.Column<double>(type: "double precision", nullable: true),
                TeamId = table.Column<int>(type: "integer", nullable: true),
                TeamAbbreviation = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                PlayerId = table.Column<int>(type: "integer", nullable: true),
                PlayerName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                ActionType = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                SubType = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                ScoreHome = table.Column<int>(type: "integer", nullable: false),
                ScoreAway = table.Column<int>(type: "integer", nullable: false),
                ScoreMargin = table.Column<int>(type: "integer", nullable: false),
                IsFieldGoal = table.Column<bool>(type: "boolean", nullable: false),
                ShotResult = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true),
                XLegacy = table.Column<int>(type: "integer", nullable: true),
                YLegacy = table.Column<int>(type: "integer", nullable: true),
                IsClutch = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlayByPlayEvents", x => x.Id);
                table.ForeignKey(
                    name: "FK_PlayByPlayEvents_Games_GameId",
                    column: x => x.GameId,
                    principalTable: "Games",
                    principalColumn: "GameId",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PlayMasteries",
            columns: table => new
            {
                PlayDefinitionId = table.Column<int>(type: "integer", nullable: false),
                TotalAttempts = table.Column<int>(type: "integer", nullable: false),
                CorrectAttempts = table.Column<int>(type: "integer", nullable: false),
                Streak = table.Column<int>(type: "integer", nullable: false),
                EaseFactor = table.Column<double>(type: "double precision", nullable: false),
                IntervalDays = table.Column<int>(type: "integer", nullable: false),
                LastReviewedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                NextReviewUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PlayMasteries", x => x.PlayDefinitionId);
                table.ForeignKey(
                    name: "FK_PlayMasteries_PlayDefinitions_PlayDefinitionId",
                    column: x => x.PlayDefinitionId,
                    principalTable: "PlayDefinitions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PossessionTags",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                GameId = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                ActionNumber = table.Column<int>(type: "integer", nullable: false),
                PlayDefinitionId = table.Column<int>(type: "integer", nullable: true),
                TagLabel = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                Notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                CreatedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PossessionTags", x => x.Id);
                table.ForeignKey(
                    name: "FK_PossessionTags_PlayDefinitions_PlayDefinitionId",
                    column: x => x.PlayDefinitionId,
                    principalTable: "PlayDefinitions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "QuizAttempts",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                PlayDefinitionId = table.Column<int>(type: "integer", nullable: false),
                QuizMode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                IsCorrect = table.Column<bool>(type: "boolean", nullable: false),
                SelectedAnswer = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                CorrectAnswer = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                ResponseTimeMs = table.Column<int>(type: "integer", nullable: true),
                AttemptedUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_QuizAttempts", x => x.Id);
                table.ForeignKey(
                    name: "FK_QuizAttempts_PlayDefinitions_PlayDefinitionId",
                    column: x => x.PlayDefinitionId,
                    principalTable: "PlayDefinitions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_GamePredictionSnapshots_Sport_GameId",
            table: "GamePredictionSnapshots",
            columns: new[] { "Sport", "GameId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_GamePredictionSnapshots_Sport_Season_GameDate",
            table: "GamePredictionSnapshots",
            columns: new[] { "Sport", "Season", "GameDate" });

        migrationBuilder.CreateIndex(
            name: "IX_Games_GameDate",
            table: "Games",
            column: "GameDate");

        migrationBuilder.CreateIndex(
            name: "IX_NbaTeamDnaStats_Season_SeasonType_TeamAbbreviation",
            table: "NbaTeamDnaStats",
            columns: new[] { "Season", "SeasonType", "TeamAbbreviation" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_NhlGames_Season_GameStatus_GameDate",
            table: "NhlGames",
            columns: new[] { "Season", "GameStatus", "GameDate" });

        migrationBuilder.CreateIndex(
            name: "IX_NhlGoalieSeasonStats_Season_SeasonType_PlayerId",
            table: "NhlGoalieSeasonStats",
            columns: new[] { "Season", "SeasonType", "PlayerId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_NhlGoalieSeasonStats_Season_TeamAbbreviation",
            table: "NhlGoalieSeasonStats",
            columns: new[] { "Season", "TeamAbbreviation" });

        migrationBuilder.CreateIndex(
            name: "IX_NhlGoalReplays_GameId_EventId",
            table: "NhlGoalReplays",
            columns: new[] { "GameId", "EventId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_NhlPlayByPlayEvents_GameId_EventId",
            table: "NhlPlayByPlayEvents",
            columns: new[] { "GameId", "EventId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_NhlPlayers_TeamAbbreviation",
            table: "NhlPlayers",
            column: "TeamAbbreviation");

        migrationBuilder.CreateIndex(
            name: "IX_NhlShifts_GameId_PlayerId_Period_ShiftNumber",
            table: "NhlShifts",
            columns: new[] { "GameId", "PlayerId", "Period", "ShiftNumber" });

        migrationBuilder.CreateIndex(
            name: "IX_NhlShots_GameId_EventId",
            table: "NhlShots",
            columns: new[] { "GameId", "EventId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_NhlShots_Season_PlayerId",
            table: "NhlShots",
            columns: new[] { "Season", "PlayerId" });

        migrationBuilder.CreateIndex(
            name: "IX_NhlShots_Season_TeamAbbreviation",
            table: "NhlShots",
            columns: new[] { "Season", "TeamAbbreviation" });

        migrationBuilder.CreateIndex(
            name: "IX_NhlSkaterSeasonStats_Season_SeasonType_PlayerId",
            table: "NhlSkaterSeasonStats",
            columns: new[] { "Season", "SeasonType", "PlayerId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_NhlSkaterSeasonStats_Season_TeamAbbreviation",
            table: "NhlSkaterSeasonStats",
            columns: new[] { "Season", "TeamAbbreviation" });

        migrationBuilder.CreateIndex(
            name: "IX_PlayByPlayEvents_GameId_ActionNumber",
            table: "PlayByPlayEvents",
            columns: new[] { "GameId", "ActionNumber" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PlayByPlayEvents_GameId_IsClutch",
            table: "PlayByPlayEvents",
            columns: new[] { "GameId", "IsClutch" });

        migrationBuilder.CreateIndex(
            name: "IX_PlayDefinitions_Slug",
            table: "PlayDefinitions",
            column: "Slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PlayDefinitions_SynergyPlayType",
            table: "PlayDefinitions",
            column: "SynergyPlayType");

        migrationBuilder.CreateIndex(
            name: "IX_PlayerGameLogs_GameId_PlayerId",
            table: "PlayerGameLogs",
            columns: new[] { "GameId", "PlayerId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PlayerGameLogs_Season_GameDate",
            table: "PlayerGameLogs",
            columns: new[] { "Season", "GameDate" });

        migrationBuilder.CreateIndex(
            name: "IX_PlayerGameLogs_Season_PlayerId",
            table: "PlayerGameLogs",
            columns: new[] { "Season", "PlayerId" });

        migrationBuilder.CreateIndex(
            name: "IX_PlayerGameLogs_Season_TeamAbbreviation",
            table: "PlayerGameLogs",
            columns: new[] { "Season", "TeamAbbreviation" });

        migrationBuilder.CreateIndex(
            name: "IX_PlayerInjuries_InjuryId",
            table: "PlayerInjuries",
            column: "InjuryId");

        migrationBuilder.CreateIndex(
            name: "IX_PlayerInjuries_Season_TeamAbbreviation",
            table: "PlayerInjuries",
            columns: new[] { "Season", "TeamAbbreviation" });

        migrationBuilder.CreateIndex(
            name: "IX_PlayerPassingStats_Season_SeasonType_PlayerId",
            table: "PlayerPassingStats",
            columns: new[] { "Season", "SeasonType", "PlayerId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PlayerPassingStats_Season_TeamAbbreviation",
            table: "PlayerPassingStats",
            columns: new[] { "Season", "TeamAbbreviation" });

        migrationBuilder.CreateIndex(
            name: "IX_Players_TeamId",
            table: "Players",
            column: "TeamId");

        migrationBuilder.CreateIndex(
            name: "IX_PlayerSeasonStats_Season_SeasonType_PlayerId",
            table: "PlayerSeasonStats",
            columns: new[] { "Season", "SeasonType", "PlayerId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PlayerSeasonStats_Season_TeamAbbreviation",
            table: "PlayerSeasonStats",
            columns: new[] { "Season", "TeamAbbreviation" });

        migrationBuilder.CreateIndex(
            name: "IX_PlayMasteries_NextReviewUtc",
            table: "PlayMasteries",
            column: "NextReviewUtc");

        migrationBuilder.CreateIndex(
            name: "IX_PlayTypeStats_Season_EntityType_TeamAbbreviation_PlayType",
            table: "PlayTypeStats",
            columns: new[] { "Season", "EntityType", "TeamAbbreviation", "PlayType" });

        migrationBuilder.CreateIndex(
            name: "IX_PossessionTags_GameId_ActionNumber",
            table: "PossessionTags",
            columns: new[] { "GameId", "ActionNumber" });

        migrationBuilder.CreateIndex(
            name: "IX_PossessionTags_PlayDefinitionId",
            table: "PossessionTags",
            column: "PlayDefinitionId");

        migrationBuilder.CreateIndex(
            name: "IX_QuizAttempts_PlayDefinitionId_AttemptedUtc",
            table: "QuizAttempts",
            columns: new[] { "PlayDefinitionId", "AttemptedUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_ScheduledGames_Season_GameStatus_GameDate",
            table: "ScheduledGames",
            columns: new[] { "Season", "GameStatus", "GameDate" });

        migrationBuilder.CreateIndex(
            name: "IX_ScraperRuns_Sport_StartedUtc",
            table: "ScraperRuns",
            columns: new[] { "Sport", "StartedUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_ScraperRuns_StartedUtc",
            table: "ScraperRuns",
            column: "StartedUtc");

        migrationBuilder.CreateIndex(
            name: "IX_Shots_GameId_GameEventId",
            table: "Shots",
            columns: new[] { "GameId", "GameEventId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Shots_Season_PlayerId",
            table: "Shots",
            columns: new[] { "Season", "PlayerId" });

        migrationBuilder.CreateIndex(
            name: "IX_Shots_Season_TeamId",
            table: "Shots",
            columns: new[] { "Season", "TeamId" });

        migrationBuilder.CreateIndex(
            name: "IX_TeamDnaSnapshots_Sport_Season_SnapshotDate",
            table: "TeamDnaSnapshots",
            columns: new[] { "Sport", "Season", "SnapshotDate" });

        migrationBuilder.CreateIndex(
            name: "IX_TeamDnaSnapshots_Sport_Season_TeamAbbreviation_SnapshotDate",
            table: "TeamDnaSnapshots",
            columns: new[] { "Sport", "Season", "TeamAbbreviation", "SnapshotDate" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Teams_Abbreviation",
            table: "Teams",
            column: "Abbreviation",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "GamePredictionSnapshots");

        migrationBuilder.DropTable(
            name: "IngestedFiles");

        migrationBuilder.DropTable(
            name: "NbaTeamDnaStats");

        migrationBuilder.DropTable(
            name: "NhlGames");

        migrationBuilder.DropTable(
            name: "NhlGoalieSeasonStats");

        migrationBuilder.DropTable(
            name: "NhlGoalReplays");

        migrationBuilder.DropTable(
            name: "NhlPlayByPlayEvents");

        migrationBuilder.DropTable(
            name: "NhlPlayers");

        migrationBuilder.DropTable(
            name: "NhlShifts");

        migrationBuilder.DropTable(
            name: "NhlShots");

        migrationBuilder.DropTable(
            name: "NhlSkaterSeasonStats");

        migrationBuilder.DropTable(
            name: "NhlTeams");

        migrationBuilder.DropTable(
            name: "PlayByPlayEvents");

        migrationBuilder.DropTable(
            name: "PlayerGameLogs");

        migrationBuilder.DropTable(
            name: "PlayerInjuries");

        migrationBuilder.DropTable(
            name: "PlayerPassingStats");

        migrationBuilder.DropTable(
            name: "Players");

        migrationBuilder.DropTable(
            name: "PlayerSeasonStats");

        migrationBuilder.DropTable(
            name: "PlayMasteries");

        migrationBuilder.DropTable(
            name: "PlayTypeStats");

        migrationBuilder.DropTable(
            name: "PossessionTags");

        migrationBuilder.DropTable(
            name: "QuizAttempts");

        migrationBuilder.DropTable(
            name: "ScheduledGames");

        migrationBuilder.DropTable(
            name: "ScraperRuns");

        migrationBuilder.DropTable(
            name: "ScraperScheduleStates");

        migrationBuilder.DropTable(
            name: "Shots");

        migrationBuilder.DropTable(
            name: "TeamDnaSnapshots");

        migrationBuilder.DropTable(
            name: "Teams");

        migrationBuilder.DropTable(
            name: "UserSettings");

        migrationBuilder.DropTable(
            name: "Games");

        migrationBuilder.DropTable(
            name: "PlayDefinitions");
    }
}
