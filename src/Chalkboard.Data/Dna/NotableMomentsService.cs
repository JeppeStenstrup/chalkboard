using System.Globalization;
using System.Text.RegularExpressions;
using Chalkboard.Core.Common;
using Chalkboard.Core.Dna;
using Chalkboard.Core.Nba;
using Chalkboard.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Chalkboard.Data.Dna;

public sealed partial class NotableMomentsService(IDbContextFactory<ChalkboardDbContext> dbFactory)
{
    [GeneratedRegex(@"^(?<team>[A-Z]{2,4})\s+(?<pts>\d+)-(?<opp>\d+)\s+run$", RegexOptions.IgnoreCase)]
    private static partial Regex RunLabelRegex();

    public async Task<Result<string>> DetectAndPersistAsync(
        int lookbackDays = 10,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var nowUtc = DateTime.UtcNow;
        var cutoffDate = DateOnly.FromDateTime(nowUtc.AddDays(-Math.Clamp(lookbackDays, 1, 30)))
            .ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        var candidates = new Dictionary<string, NotableMomentEntity>(StringComparer.OrdinalIgnoreCase);

        void AddCandidate(NotableMomentEntity entity)
        {
            candidates[entity.MomentKey] = entity;
        }

        // 1. DNA Prediction Upsets (NBA + NHL)
        var upsets = await db.GamePredictionSnapshots
            .AsNoTracking()
            .Where(s => s.IsGraded && s.WasUpset == true && string.Compare(s.GameDate, cutoffDate) >= 0)
            .OrderByDescending(s => s.GameDate)
            .Take(60)
            .ToListAsync(cancellationToken);

        foreach (var snap in upsets)
        {
            if (snap.ActualHomeScore is null || snap.ActualAwayScore is null)
                continue;

            var homeWon = snap.ActualHomeScore.Value > snap.ActualAwayScore.Value;
            var winner = homeWon ? snap.HomeTeamAbbreviation : snap.AwayTeamAbbreviation;
            var loser = homeWon ? snap.AwayTeamAbbreviation : snap.HomeTeamAbbreviation;
            var underdogProb = homeWon ? snap.HomeWinProbabilityPct : snap.AwayWinProbabilityPct;

            if (underdogProb >= 35.0)
                continue;

            var severity = underdogProb < 25.0 ? "Headline" : "Notable";
            AddCandidate(new NotableMomentEntity
            {
                MomentKey = $"{snap.Sport}:UPSET:{snap.GameId}",
                Sport = snap.Sport,
                Season = snap.Season,
                GameId = snap.GameId,
                GameDate = snap.GameDate,
                Category = "Upset",
                Severity = severity,
                TeamAbbreviation = winner,
                OpponentAbbreviation = loser,
                PlayerName = null,
                Title = Truncate($"{winner} stun {loser} as {underdogProb:0}% underdogs", 160),
                Detail = Truncate(
                    $"Final {snap.AwayTeamAbbreviation} {snap.ActualAwayScore} - {snap.HomeTeamAbbreviation} {snap.ActualHomeScore}. Pre-game DNA gave {winner} only a {underdogProb:0.0}% win probability.",
                    400),
                MetricBadge = $"{underdogProb:0}% upset",
                DetectedUtc = nowUtc
            });
        }

        // 2. NBA Scoring Runs (>= 15-2 blitz) from Play-by-Play
        var recentNbaGames = await db.Games
            .AsNoTracking()
            .Where(g => g.HomeScore != null && g.AwayScore != null && string.Compare(g.GameDate, cutoffDate) >= 0)
            .OrderByDescending(g => g.GameDate)
            .Take(35)
            .Select(g => new
            {
                g.GameId,
                g.Season,
                g.GameDate,
                Home = g.HomeTeamAbbreviation ?? "HOME",
                Away = g.AwayTeamAbbreviation ?? "AWAY",
                HomeScore = g.HomeScore!.Value,
                AwayScore = g.AwayScore!.Value
            })
            .ToListAsync(cancellationToken);

        if (recentNbaGames.Count > 0)
        {
            var gameIds = recentNbaGames.Select(g => g.GameId).ToList();
            var pbpRows = await db.PlayByPlayEvents
                .AsNoTracking()
                .Where(e => gameIds.Contains(e.GameId))
                .OrderBy(e => e.GameId)
                .ThenBy(e => e.ActionNumber)
                .Select(e => new
                {
                    e.GameId,
                    e.ActionNumber,
                    e.Period,
                    e.ScoreHome,
                    e.ScoreAway,
                    e.TeamAbbreviation
                })
                .ToListAsync(cancellationToken);

            var pbpByGame = pbpRows
                .GroupBy(e => e.GameId, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);

            foreach (var game in recentNbaGames)
            {
                if (!pbpByGame.TryGetValue(game.GameId, out var events) || events.Count < 10)
                    continue;

                var points = events
                    .Select(e => new ScoringEventPoint(e.ActionNumber, e.Period, e.ScoreHome, e.ScoreAway, e.TeamAbbreviation))
                    .ToList();

                var runMap = ScoringRunDetector.DetectRuns(
                    points,
                    game.Home,
                    game.Away,
                    minRunPoints: 15,
                    maxOpponentPoints: 2);

                if (runMap.Count == 0)
                    continue;

                string? bestTeam = null;
                var bestPts = 0;
                var bestOpp = 0;

                foreach (var label in runMap.Values.Distinct(StringComparer.Ordinal))
                {
                    var match = RunLabelRegex().Match(label);
                    if (!match.Success)
                        continue;

                    var pts = int.Parse(match.Groups["pts"].Value, CultureInfo.InvariantCulture);
                    var opp = int.Parse(match.Groups["opp"].Value, CultureInfo.InvariantCulture);
                    if (pts > bestPts)
                    {
                        bestPts = pts;
                        bestOpp = opp;
                        bestTeam = match.Groups["team"].Value.ToUpperInvariant();
                    }
                }

                if (bestTeam is null || bestPts < 15)
                    continue;

                var opponent = string.Equals(bestTeam, game.Home, StringComparison.OrdinalIgnoreCase)
                    ? game.Away
                    : game.Home;

                AddCandidate(new NotableMomentEntity
                {
                    MomentKey = $"NBA:RUN:{game.GameId}:{bestTeam}",
                    Sport = "NBA",
                    Season = game.Season,
                    GameId = game.GameId,
                    GameDate = game.GameDate,
                    Category = "ScoringRun",
                    Severity = bestPts >= 18 ? "Headline" : "Notable",
                    TeamAbbreviation = bestTeam,
                    OpponentAbbreviation = opponent,
                    PlayerName = null,
                    Title = Truncate($"{bestTeam} unleashed a {bestPts}-{bestOpp} blitz vs {opponent}", 160),
                    Detail = Truncate(
                        $"Decisive {bestPts}-{bestOpp} scoring surge in {game.Away} {game.AwayScore} - {game.Home} {game.HomeScore}.",
                        400),
                    MetricBadge = $"{bestPts}-{bestOpp} run",
                    DetectedUtc = nowUtc
                });
            }
        }

        // 3. NBA Player Explosions & Triple-Doubles
        var nbaLogs = await db.PlayerGameLogs
            .AsNoTracking()
            .Where(l => string.Compare(l.GameDate, cutoffDate) >= 0
                && (l.Pts >= 45 || l.Reb >= 20 || l.Ast >= 15 || (l.Pts >= 10 && l.Reb >= 10 && l.Ast >= 10)))
            .OrderByDescending(l => l.GameDate)
            .ThenByDescending(l => l.Pts)
            .Take(40)
            .ToListAsync(cancellationToken);

        foreach (var log in nbaLogs)
        {
            var opponent = ParseOpponentFromMatchup(log.Matchup);

            if (log.Pts >= 45)
            {
                AddCandidate(new NotableMomentEntity
                {
                    MomentKey = $"NBA:PTS:{log.GameId}:{log.PlayerId}",
                    Sport = "NBA",
                    Season = log.Season,
                    GameId = log.GameId,
                    GameDate = log.GameDate,
                    Category = "Explosion",
                    Severity = log.Pts >= 50 ? "Headline" : "Notable",
                    TeamAbbreviation = log.TeamAbbreviation,
                    OpponentAbbreviation = opponent,
                    PlayerName = log.PlayerName,
                    Title = Truncate($"{log.PlayerName} erupts for {log.Pts} PTS", 160),
                    Detail = Truncate(
                        $"{log.TeamAbbreviation} vs {opponent}: {log.Pts} PTS, {log.Reb} REB, {log.Ast} AST ({log.Fgm}/{log.Fga} FG, {log.Fg3m} 3PM).",
                        400),
                    MetricBadge = $"{log.Pts} PTS",
                    DetectedUtc = nowUtc
                });
            }
            else if (log.Pts >= 10 && log.Reb >= 10 && log.Ast >= 10)
            {
                AddCandidate(new NotableMomentEntity
                {
                    MomentKey = $"NBA:TD:{log.GameId}:{log.PlayerId}",
                    Sport = "NBA",
                    Season = log.Season,
                    GameId = log.GameId,
                    GameDate = log.GameDate,
                    Category = "TripleDouble",
                    Severity = log.Pts >= 30 ? "Headline" : "Notable",
                    TeamAbbreviation = log.TeamAbbreviation,
                    OpponentAbbreviation = opponent,
                    PlayerName = log.PlayerName,
                    Title = Truncate($"{log.PlayerName} posts {log.Pts}/{log.Reb}/{log.Ast} triple-double", 160),
                    Detail = Truncate(
                        $"{log.TeamAbbreviation} vs {opponent}: {log.Pts} PTS, {log.Reb} REB, {log.Ast} AST in {log.Minutes:0} min.",
                        400),
                    MetricBadge = $"{log.Pts}/{log.Reb}/{log.Ast}",
                    DetectedUtc = nowUtc
                });
            }
            else if (log.Reb >= 20)
            {
                AddCandidate(new NotableMomentEntity
                {
                    MomentKey = $"NBA:REB:{log.GameId}:{log.PlayerId}",
                    Sport = "NBA",
                    Season = log.Season,
                    GameId = log.GameId,
                    GameDate = log.GameDate,
                    Category = "Milestone",
                    Severity = "Notable",
                    TeamAbbreviation = log.TeamAbbreviation,
                    OpponentAbbreviation = opponent,
                    PlayerName = log.PlayerName,
                    Title = Truncate($"{log.PlayerName} dominates the glass with {log.Reb} REB", 160),
                    Detail = Truncate(
                        $"{log.TeamAbbreviation} vs {opponent}: {log.Pts} PTS, {log.Reb} REB, {log.Ast} AST.",
                        400),
                    MetricBadge = $"{log.Reb} REB",
                    DetectedUtc = nowUtc
                });
            }
            else if (log.Ast >= 15)
            {
                AddCandidate(new NotableMomentEntity
                {
                    MomentKey = $"NBA:AST:{log.GameId}:{log.PlayerId}",
                    Sport = "NBA",
                    Season = log.Season,
                    GameId = log.GameId,
                    GameDate = log.GameDate,
                    Category = "Milestone",
                    Severity = "Notable",
                    TeamAbbreviation = log.TeamAbbreviation,
                    OpponentAbbreviation = opponent,
                    PlayerName = log.PlayerName,
                    Title = Truncate($"{log.PlayerName} dishes {log.Ast} assists", 160),
                    Detail = Truncate(
                        $"{log.TeamAbbreviation} vs {opponent}: {log.Pts} PTS, {log.Ast} AST, {log.Reb} REB.",
                        400),
                    MetricBadge = $"{log.Ast} AST",
                    DetectedUtc = nowUtc
                });
            }
        }

        // 4. NHL Skater Hat Tricks & 4+ Point Nights
        var nhlSkaters = await db.NhlSkaterGameLogs
            .AsNoTracking()
            .Where(l => string.Compare(l.GameDate, cutoffDate) >= 0 && (l.Goals >= 3 || l.Points >= 4))
            .OrderByDescending(l => l.GameDate)
            .ThenByDescending(l => l.Goals)
            .ThenByDescending(l => l.Points)
            .Take(30)
            .ToListAsync(cancellationToken);

        foreach (var log in nhlSkaters)
        {
            var isHatTrick = log.Goals >= 3;
            var plusMinusText = log.PlusMinus >= 0 ? $"+{log.PlusMinus}" : log.PlusMinus.ToString(CultureInfo.InvariantCulture);
            AddCandidate(new NotableMomentEntity
            {
                MomentKey = $"NHL:SKATER:{log.GameId}:{log.PlayerId}",
                Sport = "NHL",
                Season = log.Season,
                GameId = log.GameId,
                GameDate = log.GameDate,
                Category = isHatTrick ? "HatTrick" : "Explosion",
                Severity = isHatTrick || log.Points >= 5 ? "Headline" : "Notable",
                TeamAbbreviation = log.TeamAbbreviation,
                OpponentAbbreviation = log.OpponentAbbreviation,
                PlayerName = log.PlayerName,
                Title = Truncate(
                    isHatTrick
                        ? $"{log.PlayerName} buries a hat trick ({log.Goals}G, {log.Assists}A)"
                        : $"{log.PlayerName} explodes for {log.Points} points",
                    160),
                Detail = Truncate(
                    $"{log.TeamAbbreviation} vs {log.OpponentAbbreviation}: {log.Goals}G, {log.Assists}A, {log.Shots} SOG ({plusMinusText}).",
                    400),
                MetricBadge = isHatTrick ? $"{log.Goals}G Hat Trick" : $"{log.Points} PTS",
                DetectedUtc = nowUtc
            });
        }

        // 5. NHL Goalie Masterclasses (32+ save shutout or 42+ save win)
        var nhlGoalies = await db.NhlGoalieGameLogs
            .AsNoTracking()
            .Where(l => string.Compare(l.GameDate, cutoffDate) >= 0
                && ((l.Shutout && l.Saves >= 32) || (l.Decision == "W" && l.Saves >= 42)))
            .OrderByDescending(l => l.GameDate)
            .ThenByDescending(l => l.Saves)
            .Take(20)
            .ToListAsync(cancellationToken);

        foreach (var log in nhlGoalies)
        {
            var svPct = log.SavePct ?? (log.ShotsAgainst > 0 ? (double)log.Saves / log.ShotsAgainst : 1.0);
            AddCandidate(new NotableMomentEntity
            {
                MomentKey = $"NHL:GOALIE:{log.GameId}:{log.PlayerId}",
                Sport = "NHL",
                Season = log.Season,
                GameId = log.GameId,
                GameDate = log.GameDate,
                Category = log.Shutout ? "Shutout" : "GoalieWall",
                Severity = (log.Shutout && log.Saves >= 35) || log.Saves >= 45 ? "Headline" : "Notable",
                TeamAbbreviation = log.TeamAbbreviation,
                OpponentAbbreviation = log.OpponentAbbreviation,
                PlayerName = log.PlayerName,
                Title = Truncate(
                    log.Shutout
                        ? $"{log.PlayerName} posts a {log.Saves}-save shutout"
                        : $"{log.PlayerName} steals win with {log.Saves} saves",
                    160),
                Detail = Truncate(
                    $"{log.TeamAbbreviation} vs {log.OpponentAbbreviation}: {log.Saves}/{log.ShotsAgainst} saves ({svPct:.000} SV%).",
                    400),
                MetricBadge = log.Shutout ? $"{log.Saves}-SV SO" : $"{log.Saves} Saves",
                DetectedUtc = nowUtc
            });
        }

        // Upsert by MomentKey
        var inserted = 0;
        var updated = 0;

        if (candidates.Count > 0)
        {
            var keys = candidates.Keys.ToList();
            var existingMap = await db.NotableMoments
                .Where(m => keys.Contains(m.MomentKey))
                .ToDictionaryAsync(m => m.MomentKey, StringComparer.OrdinalIgnoreCase, cancellationToken);

            foreach (var candidate in candidates.Values)
            {
                if (existingMap.TryGetValue(candidate.MomentKey, out var existing))
                {
                    if (!string.Equals(existing.Title, candidate.Title, StringComparison.Ordinal)
                        || !string.Equals(existing.Detail, candidate.Detail, StringComparison.Ordinal)
                        || !string.Equals(existing.MetricBadge, candidate.MetricBadge, StringComparison.Ordinal)
                        || !string.Equals(existing.Severity, candidate.Severity, StringComparison.Ordinal))
                    {
                        existing.Title = candidate.Title;
                        existing.Detail = candidate.Detail;
                        existing.MetricBadge = candidate.MetricBadge;
                        existing.Severity = candidate.Severity;
                        existing.DetectedUtc = nowUtc;
                        updated++;
                    }
                }
                else
                {
                    db.NotableMoments.Add(candidate);
                    inserted++;
                }
            }

            await db.SaveChangesAsync(cancellationToken);
        }

        // Prune moments older than 45 days so the feed stays lean.
        var pruneCutoff = nowUtc.AddDays(-45);
        await db.NotableMoments
            .Where(m => m.DetectedUtc < pruneCutoff)
            .ExecuteDeleteAsync(cancellationToken);

        return Result.Success($"Detected {candidates.Count} moment(s): {inserted} new, {updated} updated.");
    }

    public async Task<Result<IReadOnlyList<NotableMomentDto>>> GetRecentMomentsAsync(
        SportKind sport,
        int limit = 8,
        CancellationToken cancellationToken = default)
    {
        var sportCode = sport == SportKind.Nhl ? "NHL" : "NBA";
        var take = Math.Clamp(limit, 1, 24);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var rows = await db.NotableMoments
            .AsNoTracking()
            .Where(m => m.Sport == sportCode)
            .OrderByDescending(m => m.GameDate)
            .ThenByDescending(m => m.Severity == "Headline")
            .ThenByDescending(m => m.DetectedUtc)
            .Take(take)
            .Select(m => new NotableMomentDto(
                m.Id,
                m.MomentKey,
                m.Sport,
                m.Season,
                m.GameId,
                m.GameDate,
                m.Category,
                m.Severity,
                m.TeamAbbreviation,
                m.OpponentAbbreviation,
                m.PlayerName,
                m.Title,
                m.Detail,
                m.MetricBadge,
                m.DetectedUtc))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<NotableMomentDto>>(rows);
    }

    private static string ParseOpponentFromMatchup(string? matchup)
    {
        if (string.IsNullOrWhiteSpace(matchup))
            return "OPP";

        var parts = matchup.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length > 0 ? parts[^1].Trim().ToUpperInvariant() : "OPP";
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..(maxLength - 1)] + "…";
}
