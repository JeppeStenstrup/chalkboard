using System.Globalization;
using Chalkboard.Core.Common;
using Chalkboard.Core.Nba;
using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Nba;

public sealed class GamePrepService(
    IDbContextFactory<ChalkboardDbContext> dbFactory,
    ChalkboardPreferences preferences,
    PbpAnalyticsService pbpAnalyticsService,
    MatchupBlueprintService blueprintService)
{
    public async Task<Result<GamePrepOverviewDto>> GetOverviewAsync(
        string? teamAbbreviationOverride = null,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbFactory.CreateDbContextAsync(cancellationToken);

        var favAbbr = (!string.IsNullOrWhiteSpace(teamAbbreviationOverride)
            ? teamAbbreviationOverride
            : preferences.DefaultTeamAbbreviation ?? string.Empty).Trim().ToUpperInvariant();

        var latestSeason = await ResolveLatestSeasonAsync(dbContext, cancellationToken);
        if (string.IsNullOrWhiteSpace(latestSeason))
        {
            return Result.Success(new GamePrepOverviewDto(
                Season: string.Empty,
                InjuriesLastUpdatedUtc: null,
                HasScheduleData: false,
                HasInjuryData: false,
                FavoritePulse: null,
                NextGame: null,
                UpcomingGames: []));
        }

        var teamMeta = await dbContext.Teams
            .AsNoTracking()
            .ToDictionaryAsync(t => t.Abbreviation, StringComparer.OrdinalIgnoreCase, cancellationToken);

        if (string.IsNullOrWhiteSpace(favAbbr))
        {
            favAbbr = teamMeta.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).FirstOrDefault() ?? string.Empty;
        }

        var logs = await dbContext.PlayerGameLogs
            .AsNoTracking()
            .Where(l => l.Season == latestSeason)
            .ToListAsync(cancellationToken);

        var seasonPlayerStats = await dbContext.PlayerSeasonStats
            .AsNoTracking()
            .Where(p => p.Season == latestSeason)
            .ToListAsync(cancellationToken);

        var concludedGames = await dbContext.Games
            .AsNoTracking()
            .Where(g => g.Season == latestSeason && g.HomeScore.HasValue && g.AwayScore.HasValue)
            .ToListAsync(cancellationToken);

        var allScheduled = await dbContext.ScheduledGames
            .AsNoTracking()
            .Where(g => g.Season == latestSeason)
            .OrderBy(g => g.GameTimeUtc ?? g.GameDate)
            .ThenBy(g => g.GameId)
            .ToListAsync(cancellationToken);

        var injuries = await dbContext.PlayerInjuries
            .AsNoTracking()
            .Where(i => i.Season == latestSeason)
            .ToListAsync(cancellationToken);

        // Fallback to any injuries in DB if season string differs slightly
        if (injuries.Count == 0)
        {
            injuries = await dbContext.PlayerInjuries
                .AsNoTracking()
                .ToListAsync(cancellationToken);
        }

        // Index player season stats for injury impact enrichment
        var statsByTeamAndName = BuildPlayerStatLookup(seasonPlayerStats);

        var injuriesByTeam = injuries
            .GroupBy(i => i.TeamAbbreviation.Trim().ToUpperInvariant(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<InjuredPlayerDto>)g
                    .Select(i => MapInjury(i, statsByTeamAndName))
                    .OrderByDescending(i => i.ImpactPoints)
                    .ThenBy(i => i.PlayerName, StringComparer.OrdinalIgnoreCase)
                    .ToList(),
                StringComparer.OrdinalIgnoreCase);

        var injuriesLastUpdated = injuries
            .Select(i => i.UpdatedUtc)
            .Where(u => !string.IsNullOrWhiteSpace(u))
            .OrderByDescending(u => u, StringComparer.Ordinal)
            .FirstOrDefault();

        // Build per-game team summaries from PlayerGameLogs + Games (for opponent score)
        var gamesById = concludedGames.ToDictionary(g => g.GameId, StringComparer.OrdinalIgnoreCase);
        var teamGamesMap = BuildTeamGameSummaries(logs, gamesById);

        // Compute season summaries for all teams (for conference rank + matchup snapshots)
        var allTeamProfiles = new Dictionary<string, TeamSeasonProfile>(StringComparer.OrdinalIgnoreCase);
        foreach (var (abbr, teamGames) in teamGamesMap)
        {
            allTeamProfiles[abbr] = BuildTeamProfile(abbr, teamGames, teamMeta);
        }

        // Conference ranks
        var conferenceRanks = allTeamProfiles.Values
            .GroupBy(p => p.Conference, StringComparer.OrdinalIgnoreCase)
            .SelectMany(g => g
                .OrderByDescending(p => p.SeasonWindow.WinPct)
                .ThenByDescending(p => p.SeasonWindow.PointDiff)
                .Select((p, idx) => (p.Abbreviation, Rank: idx + 1)))
            .ToDictionary(x => x.Abbreviation, x => x.Rank, StringComparer.OrdinalIgnoreCase);

        // Build Favorite Team Pulse
        FavoriteTeamPulseDto? favPulse = null;
        if (allTeamProfiles.TryGetValue(favAbbr, out var favProfile))
        {
            var favLogs = logs
                .Where(l => string.Equals(l.TeamAbbreviation, favAbbr, StringComparison.OrdinalIgnoreCase))
                .ToList();

            var lastGame = BuildLastGameSummary(favProfile.Games, favLogs);
            var seasonLeaders = BuildTopPlayers(favProfile.Games, favLogs, maxGames: null);
            var hotHand = BuildTopPlayers(favProfile.Games, favLogs, maxGames: 10);
            var favInjuries = injuriesByTeam.GetValueOrDefault(favAbbr, []);

            favPulse = new FavoriteTeamPulseDto(
                Season: latestSeason,
                TeamAbbreviation: favAbbr,
                FullName: favProfile.FullName,
                Nickname: favProfile.Nickname,
                Conference: favProfile.Conference,
                ConferenceRank: conferenceRanks.GetValueOrDefault(favAbbr, 0),
                CurrentStreak: favProfile.CurrentStreak,
                HomeWins: favProfile.HomeWins,
                HomeLosses: favProfile.HomeLosses,
                AwayWins: favProfile.AwayWins,
                AwayLosses: favProfile.AwayLosses,
                SeasonWindow: favProfile.SeasonWindow,
                Last10Window: favProfile.Last10Window,
                LastGame: lastGame,
                SeasonLeaders: seasonLeaders,
                HotHandPlayers: hotHand,
                ActiveInjuries: favInjuries);
        }

        // Collect every team's known game dates (concluded + scheduled) for rest/B2B calculation
        var teamGameDates = BuildTeamGameDateLookup(teamGamesMap, allScheduled);

        // Load cached PBP spatial & quarter-DNA summaries once per call
        var spatialRes = await pbpAnalyticsService.GetLeagueSpatialSummaryAsync(latestSeason, cancellationToken);
        var quarterRes = await pbpAnalyticsService.GetLeagueQuarterDnaAsync(latestSeason, cancellationToken);
        var spatialSummary = spatialRes.TryGetValue(out var sp) ? sp : null;
        var quarterDna = quarterRes.TryGetValue(out var qd) ? qd : null;

        // Pre-group PlayerGameLogDto by team for fast in-memory Injury Ripple analysis
        var logDtosByTeam = logs
            .Where(l => !string.IsNullOrWhiteSpace(l.TeamAbbreviation))
            .GroupBy(l => l.TeamAbbreviation.Trim().ToUpperInvariant(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<PlayerGameLogDto>)g.Select(MatchupBlueprintService.MapLog).ToList(),
                StringComparer.OrdinalIgnoreCase);

        // Filter upcoming games for favorite team
        var todayStr = DateTime.UtcNow.AddDays(-1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var upcomingForFav = allScheduled
            .Where(g => g.GameStatus == 1
                        && string.Compare(g.GameDate, todayStr, StringComparison.Ordinal) >= 0
                        && (string.Equals(g.HomeTeamAbbreviation, favAbbr, StringComparison.OrdinalIgnoreCase)
                            || string.Equals(g.AwayTeamAbbreviation, favAbbr, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(g => g.GameTimeUtc ?? g.GameDate, StringComparer.Ordinal)
            .ThenBy(g => g.GameId, StringComparer.Ordinal)
            .ToList();

        var prepGames = new List<UpcomingPrepGameDto>(upcomingForFav.Count);
        foreach (var scheduled in upcomingForFav)
        {
            var favIsHome = string.Equals(scheduled.HomeTeamAbbreviation, favAbbr, StringComparison.OrdinalIgnoreCase);
            var oppAbbr = favIsHome
                ? scheduled.AwayTeamAbbreviation.Trim().ToUpperInvariant()
                : scheduled.HomeTeamAbbreviation.Trim().ToUpperInvariant();

            var favSnapshot = BuildMatchupSnapshot(
                favAbbr,
                isHome: favIsHome,
                scheduled.GameDate,
                allTeamProfiles,
                teamMeta,
                injuriesByTeam,
                teamGameDates,
                gamesById);

            var oppSnapshot = BuildMatchupSnapshot(
                oppAbbr,
                isHome: !favIsHome,
                scheduled.GameDate,
                allTeamProfiles,
                teamMeta,
                injuriesByTeam,
                teamGameDates,
                gamesById);

            var blueprint = blueprintService.BuildBlueprint(
                latestSeason,
                favAbbr,
                oppAbbr,
                favIsHome,
                spatialSummary,
                quarterDna,
                favSnapshot.Injuries,
                oppSnapshot.Injuries,
                logDtosByTeam.GetValueOrDefault(favAbbr, []),
                logDtosByTeam.GetValueOrDefault(oppAbbr, []));

            var h2h = BuildHeadToHead(favAbbr, oppAbbr, concludedGames);
            var prediction = GamePrepPredictionEngine.Predict(
                favSnapshot,
                oppSnapshot,
                favIsHome,
                blueprint.SpatialPredictionDelta,
                blueprint.SpatialPredictionSummary);

            prepGames.Add(new UpcomingPrepGameDto(
                GameId: scheduled.GameId,
                Season: scheduled.Season,
                GameDate: scheduled.GameDate,
                GameTimeUtc: scheduled.GameTimeUtc,
                StatusText: scheduled.StatusText,
                FavoriteIsHome: favIsHome,
                ArenaName: scheduled.ArenaName,
                ArenaCity: scheduled.ArenaCity,
                Broadcaster: scheduled.Broadcaster,
                FavoriteTeam: favSnapshot,
                OpponentTeam: oppSnapshot,
                HeadToHead: h2h,
                Prediction: prediction,
                Blueprint: blueprint));
        }

        var nextGame = prepGames.FirstOrDefault();
        var restOfUpcoming = prepGames.Skip(1).ToList();

        return Result.Success(new GamePrepOverviewDto(
            Season: latestSeason,
            InjuriesLastUpdatedUtc: injuriesLastUpdated,
            HasScheduleData: allScheduled.Count > 0,
            HasInjuryData: injuries.Count > 0,
            FavoritePulse: favPulse,
            NextGame: nextGame,
            UpcomingGames: restOfUpcoming));
    }

    private static async Task<string?> ResolveLatestSeasonAsync(
        ChalkboardDbContext dbContext,
        CancellationToken cancellationToken)
    {
        return await dbContext.ScheduledGames
            .AsNoTracking()
            .OrderByDescending(x => x.Season)
            .Select(x => x.Season)
            .FirstOrDefaultAsync(cancellationToken)
            ?? await dbContext.PlayerGameLogs
                .AsNoTracking()
                .OrderByDescending(x => x.Season)
                .Select(x => x.Season)
                .FirstOrDefaultAsync(cancellationToken)
            ?? await dbContext.PlayerSeasonStats
                .AsNoTracking()
                .OrderByDescending(x => x.Season)
                .Select(x => x.Season)
                .FirstOrDefaultAsync(cancellationToken);
    }

    private static Dictionary<string, PlayerSeasonStatEntity> BuildPlayerStatLookup(
        List<PlayerSeasonStatEntity> stats)
    {
        var map = new Dictionary<string, PlayerSeasonStatEntity>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in stats)
        {
            var exactKey = $"{s.TeamAbbreviation.ToUpperInvariant()}|{NormalizeName(s.PlayerName)}";
            map.TryAdd(exactKey, s);

            var nameOnlyKey = $"*|{NormalizeName(s.PlayerName)}";
            map.TryAdd(nameOnlyKey, s);
        }
        return map;
    }

    private static string NormalizeName(string name)
    {
        var cleaned = name.Trim().ToLowerInvariant()
            .Replace(".", string.Empty)
            .Replace("'", string.Empty)
            .Replace("-", " ");
        foreach (var suffix in new[] { " jr", " sr", " iii", " ii", " iv" })
        {
            if (cleaned.EndsWith(suffix, StringComparison.Ordinal))
            {
                cleaned = cleaned[..^suffix.Length].TrimEnd();
            }
        }
        return cleaned;
    }

    private static InjuredPlayerDto MapInjury(
        PlayerInjuryEntity entity,
        Dictionary<string, PlayerSeasonStatEntity> statLookup)
    {
        var teamAbbr = entity.TeamAbbreviation.Trim().ToUpperInvariant();
        var normName = NormalizeName(entity.PlayerName);

        if (!statLookup.TryGetValue($"{teamAbbr}|{normName}", out var stat))
        {
            statLookup.TryGetValue($"*|{normName}", out stat);
        }

        var impact = GamePrepPredictionEngine.EstimatePlayerInjuryImpact(
            entity.Status,
            stat?.MinutesPerGame,
            stat?.Pts,
            stat?.Pie);

        return new InjuredPlayerDto(
            PlayerName: entity.PlayerName,
            TeamAbbreviation: teamAbbr,
            Position: entity.Position,
            Status: entity.Status,
            InjuryType: entity.InjuryType,
            ReturnDate: entity.ReturnDate,
            ShortComment: entity.ShortComment,
            UpdatedUtc: entity.UpdatedUtc,
            SeasonPtsPerGame: stat is not null ? Math.Round(stat.Pts, 1) : null,
            SeasonMinutesPerGame: stat is not null ? Math.Round(stat.MinutesPerGame, 1) : null,
            SeasonPie: stat?.Pie,
            ImpactPoints: impact);
    }

    private static Dictionary<string, List<TeamGameRow>> BuildTeamGameSummaries(
        List<PlayerGameLogEntity> logs,
        Dictionary<string, GameEntity> gamesById)
    {
        var grouped = logs
            .Where(l => !string.IsNullOrWhiteSpace(l.TeamAbbreviation))
            .GroupBy(l => new { Team = l.TeamAbbreviation.Trim().ToUpperInvariant(), l.GameId })
            .Select(g =>
            {
                var first = g.First();
                var matchup = first.Matchup ?? string.Empty;
                var isHome = matchup.Contains("vs.", StringComparison.OrdinalIgnoreCase);
                var opponent = ParseOpponentFromMatchup(matchup, g.Key.Team);
                var pts = g.Sum(x => x.Pts);
                var plusMinus = g.Sum(x => x.PlusMinus) / 5.0;

                int? oppPts = null;
                if (gamesById.TryGetValue(g.Key.GameId, out var gameEntity))
                {
                    if (string.Equals(gameEntity.HomeTeamAbbreviation, g.Key.Team, StringComparison.OrdinalIgnoreCase))
                    {
                        oppPts = gameEntity.AwayScore;
                        isHome = true;
                        if (!string.IsNullOrWhiteSpace(gameEntity.AwayTeamAbbreviation))
                        {
                            opponent = gameEntity.AwayTeamAbbreviation.ToUpperInvariant();
                        }
                    }
                    else if (string.Equals(gameEntity.AwayTeamAbbreviation, g.Key.Team, StringComparison.OrdinalIgnoreCase))
                    {
                        oppPts = gameEntity.HomeScore;
                        isHome = false;
                        if (!string.IsNullOrWhiteSpace(gameEntity.HomeTeamAbbreviation))
                        {
                            opponent = gameEntity.HomeTeamAbbreviation.ToUpperInvariant();
                        }
                    }
                }

                oppPts ??= (int)Math.Round(pts - plusMinus);

                return new TeamGameRow(
                    TeamAbbreviation: g.Key.Team,
                    GameId: g.Key.GameId,
                    GameDate: first.GameDate,
                    OpponentAbbreviation: opponent,
                    IsHome: isHome,
                    Win: g.Any(x => string.Equals(x.WinLoss, "W", StringComparison.OrdinalIgnoreCase)),
                    Loss: g.Any(x => string.Equals(x.WinLoss, "L", StringComparison.OrdinalIgnoreCase)),
                    Pts: pts,
                    OppPts: oppPts,
                    PointDiff: oppPts.HasValue ? pts - oppPts.Value : plusMinus,
                    Fgm: g.Sum(x => x.Fgm),
                    Fga: g.Sum(x => x.Fga),
                    Fg3m: g.Sum(x => x.Fg3m),
                    Fg3a: g.Sum(x => x.Fg3a),
                    Ftm: g.Sum(x => x.Ftm),
                    Fta: g.Sum(x => x.Fta),
                    Reb: g.Sum(x => x.Reb),
                    Ast: g.Sum(x => x.Ast),
                    Tov: g.Sum(x => x.Tov));
            })
            .GroupBy(r => r.TeamAbbreviation, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(r => r.GameDate, StringComparer.Ordinal)
                      .ThenByDescending(r => r.GameId, StringComparer.Ordinal)
                      .ToList(),
                StringComparer.OrdinalIgnoreCase);

        return grouped;
    }

    private static string ParseOpponentFromMatchup(string matchup, string teamAbbr)
    {
        if (string.IsNullOrWhiteSpace(matchup))
        {
            return "OPP";
        }

        var parts = matchup.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var last = parts.LastOrDefault()?.Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(last) && !string.Equals(last, teamAbbr, StringComparison.OrdinalIgnoreCase))
        {
            return last;
        }
        return "OPP";
    }

    private static TeamSeasonProfile BuildTeamProfile(
        string abbr,
        List<TeamGameRow> gamesDesc,
        Dictionary<string, TeamEntity> teamMeta)
    {
        teamMeta.TryGetValue(abbr, out var meta);
        var alignment = NbaConferenceCatalog.GetAlignment(abbr);

        var seasonWindow = AggregateWindow("Whole Season", gamesDesc);
        var last10 = gamesDesc.Take(10).ToList();
        var last10Window = AggregateWindow("Last 10", last10);

        var homeGames = gamesDesc.Where(g => g.IsHome).ToList();
        var awayGames = gamesDesc.Where(g => !g.IsHome).ToList();

        var streak = ComputeStreak(gamesDesc);

        return new TeamSeasonProfile(
            Abbreviation: abbr,
            FullName: meta?.FullName ?? abbr,
            Nickname: meta?.Nickname ?? abbr,
            Conference: alignment.Conference,
            CurrentStreak: streak,
            HomeWins: homeGames.Count(g => g.Win),
            HomeLosses: homeGames.Count(g => g.Loss),
            AwayWins: awayGames.Count(g => g.Win),
            AwayLosses: awayGames.Count(g => g.Loss),
            SeasonWindow: seasonWindow,
            Last10Window: last10Window,
            Games: gamesDesc);
    }

    private static TeamPulseWindowDto AggregateWindow(string label, List<TeamGameRow> games)
    {
        var gp = games.Count;
        if (gp == 0)
        {
            return new TeamPulseWindowDto(label, 0, 0, 0, 0, 0, null, 0, 0, 0, 0, 0, 0, 0);
        }

        var wins = games.Count(g => g.Win);
        var losses = games.Count(g => g.Loss);
        var totalPts = games.Sum(g => g.Pts);
        var totalFgm = games.Sum(g => g.Fgm);
        var totalFga = games.Sum(g => g.Fga);
        var total3m = games.Sum(g => g.Fg3m);
        var total3a = games.Sum(g => g.Fg3a);
        var totalFta = games.Sum(g => g.Fta);
        var totalReb = games.Sum(g => g.Reb);
        var totalAst = games.Sum(g => g.Ast);
        var totalTov = games.Sum(g => g.Tov);

        var ptsPg = Math.Round((double)totalPts / gp, 1);
        var oppGames = games.Where(g => g.OppPts.HasValue).ToList();
        double? oppPg = oppGames.Count > 0 ? Math.Round(oppGames.Average(g => g.OppPts!.Value), 1) : null;
        var pointDiff = Math.Round(games.Average(g => g.PointDiff), 1);

        var fgPct = totalFga > 0 ? Math.Round(totalFgm * 100.0 / totalFga, 1) : 0;
        var fg3Pct = total3a > 0 ? Math.Round(total3m * 100.0 / total3a, 1) : 0;
        var tsa = totalFga + 0.44 * totalFta;
        var tsPct = tsa > 0 ? Math.Round(totalPts * 100.0 / (2.0 * tsa), 1) : 0;

        return new TeamPulseWindowDto(
            Label: label,
            GamesPlayed: gp,
            Wins: wins,
            Losses: losses,
            WinPct: Math.Round(wins * 100.0 / gp, 1),
            PtsPerGame: ptsPg,
            OppPtsPerGame: oppPg,
            PointDiff: pointDiff,
            FgPct: fgPct,
            Fg3Pct: fg3Pct,
            TsPct: tsPct,
            RebPerGame: Math.Round((double)totalReb / gp, 1),
            AstPerGame: Math.Round((double)totalAst / gp, 1),
            TovPerGame: Math.Round((double)totalTov / gp, 1));
    }

    private static string ComputeStreak(List<TeamGameRow> gamesDesc)
    {
        if (gamesDesc.Count == 0)
        {
            return "—";
        }

        var firstIsWin = gamesDesc[0].Win;
        var count = 0;
        foreach (var g in gamesDesc)
        {
            if (g.Win == firstIsWin && (g.Win || g.Loss))
            {
                count++;
            }
            else
            {
                break;
            }
        }

        return count > 0 ? $"{(firstIsWin ? "W" : "L")}{count}" : "—";
    }

    private static LastGameSummaryDto? BuildLastGameSummary(
        List<TeamGameRow> gamesDesc,
        List<PlayerGameLogEntity> teamLogs)
    {
        var last = gamesDesc.FirstOrDefault();
        if (last is null)
        {
            return null;
        }

        var gameLogs = teamLogs
            .Where(l => string.Equals(l.GameId, last.GameId, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(l => l.Pts)
            .ThenByDescending(l => l.Reb + l.Ast)
            .Take(3)
            .Select(l => new LastGamePerformerDto(
                PlayerId: l.PlayerId,
                PlayerName: l.PlayerName,
                Minutes: Math.Round(l.Minutes, 1),
                Pts: l.Pts,
                Reb: l.Reb,
                Ast: l.Ast,
                Stl: l.Stl,
                Blk: l.Blk,
                Fgm: l.Fgm,
                Fga: l.Fga,
                Fg3m: l.Fg3m,
                Fg3a: l.Fg3a,
                PlusMinus: l.PlusMinus))
            .ToList();

        var fgPct = last.Fga > 0 ? Math.Round(last.Fgm * 100.0 / last.Fga, 1) : 0;
        var fg3Pct = last.Fg3a > 0 ? Math.Round(last.Fg3m * 100.0 / last.Fg3a, 1) : 0;
        var tsa = last.Fga + 0.44 * last.Fta;
        var tsPct = tsa > 0 ? Math.Round(last.Pts * 100.0 / (2.0 * tsa), 1) : 0;

        return new LastGameSummaryDto(
            GameId: last.GameId,
            GameDate: last.GameDate,
            OpponentAbbreviation: last.OpponentAbbreviation,
            IsHome: last.IsHome,
            TeamScore: last.Pts,
            OpponentScore: last.OppPts ?? 0,
            Won: last.Win,
            FgPct: fgPct,
            Fg3Pct: fg3Pct,
            TsPct: tsPct,
            Reb: last.Reb,
            Ast: last.Ast,
            Tov: last.Tov,
            TopPerformers: gameLogs);
    }

    private static IReadOnlyList<HotHandPlayerDto> BuildTopPlayers(
        List<TeamGameRow> gamesDesc,
        List<PlayerGameLogEntity> teamLogs,
        int? maxGames)
    {
        var windowGames = maxGames.HasValue ? gamesDesc.Take(maxGames.Value) : gamesDesc;
        var windowIds = windowGames
            .Select(g => g.GameId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (windowIds.Count == 0)
        {
            return [];
        }

        var minGp = Math.Min(3, windowIds.Count);
        return teamLogs
            .Where(l => windowIds.Contains(l.GameId))
            .GroupBy(l => new { l.PlayerId, l.PlayerName })
            .Select(g =>
            {
                var gp = g.Count();
                var pts = g.Sum(x => x.Pts);
                var fga = g.Sum(x => x.Fga);
                var fta = g.Sum(x => x.Fta);
                var tsa = fga + 0.44 * fta;
                var tsPct = tsa > 0 ? Math.Round(pts * 100.0 / (2.0 * tsa), 1) : 0;

                return new HotHandPlayerDto(
                    PlayerId: g.Key.PlayerId,
                    PlayerName: g.Key.PlayerName,
                    GamesPlayed: gp,
                    PtsPerGame: Math.Round((double)pts / gp, 1),
                    RebPerGame: Math.Round((double)g.Sum(x => x.Reb) / gp, 1),
                    AstPerGame: Math.Round((double)g.Sum(x => x.Ast) / gp, 1),
                    TsPct: tsPct,
                    PlusMinusPerGame: Math.Round(g.Average(x => x.PlusMinus), 1));
            })
            .Where(p => p.GamesPlayed >= minGp)
            .OrderByDescending(p => p.PtsPerGame + p.AstPerGame * 0.6 + p.RebPerGame * 0.4)
            .Take(3)
            .ToList();
    }

    private static Dictionary<string, List<DateOnly>> BuildTeamGameDateLookup(
        Dictionary<string, List<TeamGameRow>> teamGamesMap,
        List<ScheduledGameEntity> allScheduled)
    {
        var dates = new Dictionary<string, HashSet<DateOnly>>(StringComparer.OrdinalIgnoreCase);

        void AddDate(string abbr, string rawDate)
        {
            if (string.IsNullOrWhiteSpace(abbr) || !TryParseDate(rawDate, out var parsed))
            {
                return;
            }
            if (!dates.TryGetValue(abbr, out var set))
            {
                set = [];
                dates[abbr] = set;
            }
            set.Add(parsed);
        }

        foreach (var (abbr, rows) in teamGamesMap)
        {
            foreach (var r in rows)
            {
                AddDate(abbr, r.GameDate);
            }
        }

        foreach (var s in allScheduled)
        {
            AddDate(s.HomeTeamAbbreviation, s.GameDate);
            AddDate(s.AwayTeamAbbreviation, s.GameDate);
        }

        return dates.ToDictionary(
            kvp => kvp.Key,
            kvp => kvp.Value.OrderBy(d => d).ToList(),
            StringComparer.OrdinalIgnoreCase);
    }

    private static (int? RestDays, bool IsBackToBack) ComputeRest(
        string teamAbbr,
        string gameDateRaw,
        Dictionary<string, List<DateOnly>> teamGameDates)
    {
        if (!TryParseDate(gameDateRaw, out var targetDate)
            || !teamGameDates.TryGetValue(teamAbbr, out var dates))
        {
            return (null, false);
        }

        DateOnly? previous = null;
        foreach (var d in dates)
        {
            if (d < targetDate)
            {
                previous = d;
            }
            else
            {
                break;
            }
        }

        if (!previous.HasValue)
        {
            return (null, false);
        }

        var gap = targetDate.DayNumber - previous.Value.DayNumber;
        if (gap <= 1)
        {
            return (0, true);
        }

        return (Math.Min(gap - 1, 7), false);
    }

    private static TeamMatchupSnapshotDto BuildMatchupSnapshot(
        string abbr,
        bool isHome,
        string gameDate,
        Dictionary<string, TeamSeasonProfile> profiles,
        Dictionary<string, TeamEntity> teamMeta,
        Dictionary<string, IReadOnlyList<InjuredPlayerDto>> injuriesByTeam,
        Dictionary<string, List<DateOnly>> teamGameDates,
        Dictionary<string, GameEntity> gamesById)
    {
        profiles.TryGetValue(abbr, out var profile);
        teamMeta.TryGetValue(abbr, out var meta);
        var (restDays, isB2b) = ComputeRest(abbr, gameDate, teamGameDates);
        var injuries = injuriesByTeam.GetValueOrDefault(abbr, []);

        if (profile is null)
        {
            return new TeamMatchupSnapshotDto(
                Abbreviation: abbr,
                FullName: meta?.FullName ?? abbr,
                Nickname: meta?.Nickname ?? abbr,
                Wins: 0,
                Losses: 0,
                WinPct: 50.0,
                Last10Wins: 0,
                Last10Losses: 0,
                SplitLabel: isHome ? "Home" : "Away",
                SplitWins: 0,
                SplitLosses: 0,
                PtsPerGame: 0,
                OppPtsPerGame: null,
                PointDiff: 0,
                Last10PointDiff: 0,
                RestDays: restDays,
                IsBackToBack: isB2b,
                Injuries: injuries,
                RecentGames: []);
        }

        var recentGames = profile.Games
            .Take(10)
            .Reverse()
            .Select(g => new TeamRecentGameDto(
                GameId: g.GameId,
                GameDate: g.GameDate,
                TeamAbbreviation: g.TeamAbbreviation,
                OpponentAbbreviation: g.OpponentAbbreviation,
                IsHome: g.IsHome,
                TeamScore: g.Pts,
                OpponentScore: g.OppPts ?? 0,
                Won: g.Win,
                HasGameDetail: gamesById.ContainsKey(g.GameId)))
            .ToList();

        return new TeamMatchupSnapshotDto(
            Abbreviation: abbr,
            FullName: profile.FullName,
            Nickname: profile.Nickname,
            Wins: profile.SeasonWindow.Wins,
            Losses: profile.SeasonWindow.Losses,
            WinPct: profile.SeasonWindow.WinPct,
            Last10Wins: profile.Last10Window.Wins,
            Last10Losses: profile.Last10Window.Losses,
            SplitLabel: isHome ? "Home" : "Away",
            SplitWins: isHome ? profile.HomeWins : profile.AwayWins,
            SplitLosses: isHome ? profile.HomeLosses : profile.AwayLosses,
            PtsPerGame: profile.SeasonWindow.PtsPerGame,
            OppPtsPerGame: profile.SeasonWindow.OppPtsPerGame,
            PointDiff: profile.SeasonWindow.PointDiff,
            Last10PointDiff: profile.Last10Window.PointDiff,
            RestDays: restDays,
            IsBackToBack: isB2b,
            Injuries: injuries,
            RecentGames: recentGames);
    }

    private static HeadToHeadSummaryDto BuildHeadToHead(
        string favAbbr,
        string oppAbbr,
        List<GameEntity> concludedGames)
    {
        var meetings = concludedGames
            .Where(g =>
                (string.Equals(g.HomeTeamAbbreviation, favAbbr, StringComparison.OrdinalIgnoreCase)
                 && string.Equals(g.AwayTeamAbbreviation, oppAbbr, StringComparison.OrdinalIgnoreCase))
                || (string.Equals(g.HomeTeamAbbreviation, oppAbbr, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(g.AwayTeamAbbreviation, favAbbr, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(g => g.GameDate, StringComparer.Ordinal)
            .Select(g =>
            {
                var favIsHome = string.Equals(g.HomeTeamAbbreviation, favAbbr, StringComparison.OrdinalIgnoreCase);
                var favScore = favIsHome ? g.HomeScore!.Value : g.AwayScore!.Value;
                var oppScore = favIsHome ? g.AwayScore!.Value : g.HomeScore!.Value;
                return new HeadToHeadGameDto(
                    GameId: g.GameId,
                    GameDate: g.GameDate,
                    FavoriteIsHome: favIsHome,
                    FavoriteScore: favScore,
                    OpponentScore: oppScore,
                    FavoriteWon: favScore > oppScore);
            })
            .ToList();

        return new HeadToHeadSummaryDto(
            FavoriteWins: meetings.Count(m => m.FavoriteWon),
            OpponentWins: meetings.Count(m => !m.FavoriteWon),
            Games: meetings);
    }

    private static bool TryParseDate(string? raw, out DateOnly parsed)
    {
        if (!string.IsNullOrWhiteSpace(raw) && raw.Length >= 10
            && DateOnly.TryParseExact(raw[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
        {
            return true;
        }
        parsed = default;
        return false;
    }

    private sealed record TeamGameRow(
        string TeamAbbreviation,
        string GameId,
        string GameDate,
        string OpponentAbbreviation,
        bool IsHome,
        bool Win,
        bool Loss,
        int Pts,
        int? OppPts,
        double PointDiff,
        int Fgm,
        int Fga,
        int Fg3m,
        int Fg3a,
        int Ftm,
        int Fta,
        int Reb,
        int Ast,
        int Tov);

    private sealed record TeamSeasonProfile(
        string Abbreviation,
        string FullName,
        string Nickname,
        string Conference,
        string CurrentStreak,
        int HomeWins,
        int HomeLosses,
        int AwayWins,
        int AwayLosses,
        TeamPulseWindowDto SeasonWindow,
        TeamPulseWindowDto Last10Window,
        List<TeamGameRow> Games);
}
