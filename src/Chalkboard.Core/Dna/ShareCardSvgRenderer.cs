using System.Globalization;
using System.Security;
using System.Text;
using Chalkboard.Core.Common;

namespace Chalkboard.Core.Dna;

/// <summary>
/// Pure-domain 1200x630 dark-slate SVG card generator for NBA and NHL
/// Pre-Game Blueprints, Post-Game Autopsies, and Fun Stat leaderboards.
/// </summary>
public static class ShareCardSvgRenderer
{
    public const int Width = 1200;
    public const int Height = 630;
    public const int RenderVersion = 10;
    private const string FontSans = "DejaVu Sans, sans-serif";
    private const string FontMono = "DejaVu Sans Mono, monospace";

    public static string RenderGameCardSvg(GameShareCardData data, bool forcePreview = false) =>
        (!forcePreview && data.IsCompleted && data.Autopsy is not null)
            ? RenderGameAutopsySvg(data)
            : RenderGamePreviewSvg(data);

    public static string RenderGameAutopsySvg(GameShareCardData data)
    {
        var autopsy = data.Autopsy;
        var awayPalette = TeamColors.Get(data.Sport, data.AwayTeam);
        var homePalette = TeamColors.Get(data.Sport, data.HomeTeam);
        var matchupColors = TeamColors.ResolveMatchup(data.Sport, data.AwayTeam, data.HomeTeam, isDark: true);

        var verdictText = autopsy is null
            ? "FINAL"
            : autopsy.WasUpset
                ? "UPSET"
                : autopsy.PredictionCorrect
                    ? "EXPECTED"
                    : "TOSS-UP";
        var verdictBg = autopsy?.WasUpset == true ? "#92400e" : autopsy?.PredictionCorrect == true ? "#065f46" : "#1e3a8a";
        var verdictFg = autopsy?.WasUpset == true ? "#fde68a" : autopsy?.PredictionCorrect == true ? "#a7f3d0" : "#bfdbfe";

        var sb = new StringBuilder(4096);
        BeginSvg(sb, $"{data.AwayTeam} @ {data.HomeTeam} Post-Game Autopsy");

        // Header bar
        AppendHeader(
            sb,
            sportLabel: $"{data.Sport.DisplayName()} · POST-GAME AUTOPSY",
            dateLabel: $"{data.GameDate} · {data.Season}",
            badgeText: verdictText,
            badgeBg: verdictBg,
            badgeFg: verdictFg,
            modelAccuracy: data.ModelAccuracy);

        // Scoreboard strip
        sb.Append("""<rect x="40" y="92" width="1120" height="118" rx="14" fill="#111827" stroke="#1e293b" stroke-width="1.5" />""");

        // Away team
        AppendTeamBadge(sb, 66, 118, data.AwayTeam, awayPalette);
        sb.Append($"""<text x="152" y="144" font-family="{FontSans}" font-size="24" font-weight="700" fill="#f8fafc">{Esc(Trunc(data.AwayFullName, 24))}</text>""");
        sb.Append($"""<text x="152" y="172" font-family="{FontMono}" font-size="14" fill="#94a3b8">{Esc(data.AwayRecord)} · AWAY</text>""");
        var awayWon = (data.AwayScore ?? 0) > (data.HomeScore ?? 0);
        sb.Append($"""<text x="530" y="168" text-anchor="end" font-family="{FontMono}" font-size="52" font-weight="700" fill="{(awayWon ? "#ffffff" : "#94a3b8")}">{data.AwayScore?.ToString(CultureInfo.InvariantCulture) ?? "-"}</text>""");

        // Center divider
        sb.Append($"""<text x="600" y="158" text-anchor="middle" font-family="{FontMono}" font-size="18" font-weight="700" fill="#64748b">FINAL</text>""");
        if (autopsy is not null)
        {
            var prePick = $"Pre-Game: {autopsy.PreGamePrediction.FavoredTeamAbbreviation} {Math.Max(autopsy.PreGamePrediction.HomeWinProbabilityPct, autopsy.PreGamePrediction.AwayWinProbabilityPct):0.0}%";
            sb.Append($"""<text x="600" y="186" text-anchor="middle" font-family="{FontSans}" font-size="13" fill="#94a3b8">{Esc(prePick)}</text>""");
        }

        // Home team
        var homeWon = (data.HomeScore ?? 0) > (data.AwayScore ?? 0);
        sb.Append($"""<text x="670" y="168" text-anchor="start" font-family="{FontMono}" font-size="52" font-weight="700" fill="{(homeWon ? "#ffffff" : "#94a3b8")}">{data.HomeScore?.ToString(CultureInfo.InvariantCulture) ?? "-"}</text>""");
        sb.Append($"""<text x="1048" y="144" text-anchor="end" font-family="{FontSans}" font-size="24" font-weight="700" fill="#f8fafc">{Esc(Trunc(data.HomeFullName, 24))}</text>""");
        sb.Append($"""<text x="1048" y="172" text-anchor="end" font-family="{FontMono}" font-size="14" fill="#94a3b8">HOME · {Esc(data.HomeRecord)}</text>""");
        AppendTeamBadge(sb, 1068, 118, data.HomeTeam, homePalette);

        // Outcome headline
        var headline = autopsy?.OutcomeHeadline ?? $"{data.AwayTeam} {data.AwayScore} - {data.HomeScore} {data.HomeTeam}";
        var summary = autopsy?.WhyItHappenedSummary ?? string.Empty;
        sb.Append($"""<text x="44" y="248" font-family="{FontSans}" font-size="20" font-weight="700" fill="#f8fafc">{Esc(Trunc(headline, 86))}</text>""");
        if (!string.IsNullOrWhiteSpace(summary))
        {
            sb.Append($"""<text x="44" y="274" font-family="{FontSans}" font-size="14" fill="#cbd5e1">{Esc(Trunc(summary, 118))}</text>""");
        }

        // Left panel: Graded Pre-Game Keys (all 6 balanced across both teams)
        var totalGraded = autopsy?.GradedKeys.Count ?? 0;
        var keys = SelectBalancedGradedKeys(autopsy?.GradedKeys, data.AwayTeam, data.HomeTeam, maxTotal: 6);
        sb.Append("""<rect x="40" y="294" width="546" height="256" rx="12" fill="#111827" stroke="#1e293b" stroke-width="1.2" />""");
        sb.Append($"""<text x="60" y="322" font-family="{FontMono}" font-size="13" font-weight="700" fill="#94a3b8">PRE-GAME KEYS REPORT CARD</text>""");
        if (totalGraded > keys.Count)
        {
            sb.Append($"""<text x="568" y="322" text-anchor="end" font-family="{FontMono}" font-size="11" font-weight="700" fill="#64748b">{keys.Count} OF {totalGraded}</text>""");
        }

        if (keys.Count == 0)
        {
            sb.Append($"""<text x="60" y="366" font-family="{FontSans}" font-size="14" fill="#64748b">No pre-game keys graded for this game.</text>""");
        }
        else
        {
            for (int i = 0; i < keys.Count; i++)
            {
                var gk = keys[i];
                var y = 335 + i * 35;
                var isHeld = string.Equals(gk.Verdict, "Held", StringComparison.OrdinalIgnoreCase);
                var isBroke = string.Equals(gk.Verdict, "Broke", StringComparison.OrdinalIgnoreCase);
                var pillBg = isHeld ? "#065f46" : isBroke ? "#7f1d1d" : "#334155";
                var pillFg = isHeld ? "#a7f3d0" : isBroke ? "#fecaca" : "#e2e8f0";
                var teamColor = string.Equals(gk.Key.TeamAbbreviation, data.AwayTeam, StringComparison.OrdinalIgnoreCase)
                    ? matchupColors.First
                    : matchupColors.Second;

                sb.Append($"""<rect x="58" y="{y}" width="510" height="30" rx="7" fill="#0f172a" stroke="#1e293b" stroke-width="1" />""");
                sb.Append($"""<text x="70" y="{y + 19}" font-family="{FontMono}" font-size="11" font-weight="700" fill="{teamColor}">{Esc(gk.Key.TeamAbbreviation)}</text>""");
                sb.Append($"""<text x="104" y="{y + 19}" font-family="{FontSans}" font-size="11.5" font-weight="600" fill="#f8fafc">{Esc(Trunc(gk.Key.Title, 36))}</text>""");
                sb.Append($"""<text x="494" y="{y + 19}" text-anchor="end" font-family="{FontMono}" font-size="11" fill="#94a3b8">{Esc(Trunc(FormatKeyComparison(gk), 22))}</text>""");
                sb.Append($"""<rect x="504" y="{y + 5}" width="56" height="20" rx="10" fill="{pillBg}" />""");
                sb.Append($"""<text x="532" y="{y + 19}" text-anchor="middle" font-family="{FontMono}" font-size="10" font-weight="700" fill="{pillFg}">{Esc(gk.Verdict.ToUpperInvariant())}</text>""");
            }
        }

        // Right panel: Expected vs Actual DNA
        sb.Append("""<rect x="614" y="294" width="546" height="256" rx="12" fill="#111827" stroke="#1e293b" stroke-width="1.2" />""");
        sb.Append($"""<text x="646" y="324" font-family="{FontMono}" font-size="13" font-weight="700" fill="#94a3b8">STAT</text>""");
        sb.Append($"""<text x="900" y="324" text-anchor="end" font-family="{FontMono}" font-size="12" font-weight="700" fill="{matchupColors.First}">{Esc(data.AwayTeam)} AVG / GAME</text>""");
        sb.Append($"""<text x="1128" y="324" text-anchor="end" font-family="{FontMono}" font-size="12" font-weight="700" fill="{matchupColors.Second}">{Esc(data.HomeTeam)} AVG / GAME</text>""");

        var stats = autopsy?.ExpectedVsActualStats.Take(4).ToList() ?? [];
        if (stats.Count == 0)
        {
            sb.Append($"""<text x="634" y="366" font-family="{FontSans}" font-size="14" fill="#64748b">DNA comparison metrics pending.</text>""");
        }
        else
        {
            for (int i = 0; i < stats.Count; i++)
            {
                var st = stats[i];
                var y = 342 + i * 50;
                sb.Append($"""<rect x="632" y="{y}" width="510" height="42" rx="8" fill="#0f172a" stroke="#1e293b" stroke-width="1" />""");
                sb.Append($"""<text x="646" y="{y + 26}" font-family="{FontSans}" font-size="13" font-weight="600" fill="#e2e8f0">{Esc(Trunc(st.Label, 22))}</text>""");
                sb.Append($"""<text x="900" y="{y + 26}" text-anchor="end" font-family="{FontMono}" font-size="13" fill="#cbd5e1">{Esc($"{st.AwayExpected} / {st.AwayActual}")}</text>""");
                sb.Append($"""<text x="1128" y="{y + 26}" text-anchor="end" font-family="{FontMono}" font-size="13" fill="#cbd5e1">{Esc($"{st.HomeExpected} / {st.HomeActual}")}</text>""");
            }
        }

        AppendFooter(sb, data.SiteLabel);
        sb.Append("</svg>");
        return sb.ToString();
    }

    public static string RenderGamePreviewSvg(GameShareCardData data)
    {
        var awayPalette = TeamColors.Get(data.Sport, data.AwayTeam);
        var homePalette = TeamColors.Get(data.Sport, data.HomeTeam);
        var matchupColors = TeamColors.ResolveMatchup(data.Sport, data.AwayTeam, data.HomeTeam, isDark: true);
        var pred = data.Clash.Prediction;

        var sb = new StringBuilder(4096);
        BeginSvg(sb, $"{data.AwayTeam} @ {data.HomeTeam} Pre-Game Blueprint");

        AppendHeader(
            sb,
            sportLabel: $"{data.Sport.DisplayName()} · PRE-GAME BLUEPRINT",
            dateLabel: $"{data.GameDate} · {data.Season}",
            badgeText: pred.VolatilityLabel.ToUpperInvariant(),
            badgeBg: "#1e3a8a",
            badgeFg: "#bfdbfe",
            modelAccuracy: data.ModelAccuracy);

        // Matchup strip
        sb.Append("""<rect x="40" y="92" width="1120" height="148" rx="14" fill="#111827" stroke="#1e293b" stroke-width="1.5" />""");

        AppendTeamBadge(sb, 66, 114, data.AwayTeam, awayPalette);
        sb.Append($"""<text x="152" y="138" font-family="{FontSans}" font-size="24" font-weight="700" fill="#f8fafc">{Esc(Trunc(data.AwayFullName, 26))}</text>""");
        sb.Append($"""<text x="152" y="164" font-family="{FontMono}" font-size="14" fill="#94a3b8">{Esc(data.AwayRecord)} · AWAY</text>""");

        sb.Append($"""<text x="600" y="142" text-anchor="middle" font-family="{FontMono}" font-size="14" font-weight="700" fill="#94a3b8">WIN PROBABILITY</text>""");
        sb.Append($"""<text x="600" y="168" text-anchor="middle" font-family="{FontSans}" font-size="15" font-weight="700" fill="#f8fafc">{Esc($"{pred.FavoredTeamAbbreviation} by {Math.Abs(pred.ProjectedHomeMargin):0.0} {pred.MarginUnit}")}</text>""");

        sb.Append($"""<text x="1048" y="138" text-anchor="end" font-family="{FontSans}" font-size="24" font-weight="700" fill="#f8fafc">{Esc(Trunc(data.HomeFullName, 26))}</text>""");
        sb.Append($"""<text x="1048" y="164" text-anchor="end" font-family="{FontMono}" font-size="14" fill="#94a3b8">HOME · {Esc(data.HomeRecord)}</text>""");
        AppendTeamBadge(sb, 1068, 114, data.HomeTeam, homePalette);

        // Win probability bar
        var awayPct = Math.Clamp(pred.AwayWinProbabilityPct, 5.0, 95.0);
        var homePct = 100.0 - awayPct;
        var barW = 1068.0;
        var awayW = barW * (awayPct / 100.0);
        var homeW = barW - awayW;
        sb.Append($"""<text x="66" y="196" font-family="{FontMono}" font-size="13" font-weight="700" fill="{matchupColors.First}">{Esc(data.AwayTeam)} {pred.AwayWinProbabilityPct:0.0}%</text>""");
        sb.Append($"""<text x="1134" y="196" text-anchor="end" font-family="{FontMono}" font-size="13" font-weight="700" fill="{matchupColors.Second}">{Esc(data.HomeTeam)} {pred.HomeWinProbabilityPct:0.0}%</text>""");
        sb.Append("""<rect x="66" y="206" width="1068" height="16" rx="8" fill="#1e293b" />""");
        sb.Append($"""<rect x="66" y="206" width="{awayW.ToString("0.0", CultureInfo.InvariantCulture)}" height="16" rx="8" fill="{matchupColors.First}" />""");
        sb.Append($"""<rect x="{(66.0 + awayW).ToString("0.0", CultureInfo.InvariantCulture)}" y="206" width="{homeW.ToString("0.0", CultureInfo.InvariantCulture)}" height="16" rx="8" fill="{matchupColors.Second}" />""");

        // Left panel: Style Clashes
        sb.Append("""<rect x="40" y="260" width="546" height="290" rx="12" fill="#111827" stroke="#1e293b" stroke-width="1.2" />""");
        sb.Append($"""<text x="60" y="290" font-family="{FontMono}" font-size="13" font-weight="700" fill="#94a3b8">KEY STYLE CLASHES</text>""");

        var clashes = (data.Clash.LookOutForAlerts.Count > 0 ? data.Clash.LookOutForAlerts : data.Clash.AllClashes).Take(3).ToList();
        if (clashes.Count == 0)
        {
            sb.Append($"""<text x="60" y="330" font-family="{FontSans}" font-size="14" fill="#64748b">Balanced stylistic matchup.</text>""");
        }
        else
        {
            for (int i = 0; i < clashes.Count; i++)
            {
                var c = clashes[i];
                var y = 302 + i * 80;
                sb.Append($"""<rect x="58" y="{y}" width="510" height="74" rx="8" fill="#0f172a" stroke="#1e293b" stroke-width="1" />""");
                sb.Append($"""<text x="72" y="{y + 21}" font-family="{FontSans}" font-size="13.5" font-weight="700" fill="#f8fafc">{Esc(Trunc(c.Title, 48))}</text>""");
                sb.Append($"""<text x="554" y="{y + 21}" text-anchor="end" font-family="{FontMono}" font-size="11.5" font-weight="700" fill="#38bdf8">EDGE: {Esc(c.AdvantageTeam)}</text>""");

                if (!string.IsNullOrWhiteSpace(c.AwayStatBacking) || !string.IsNullOrWhiteSpace(c.HomeStatBacking))
                {
                    if (!string.IsNullOrWhiteSpace(c.AwayStatBacking))
                    {
                        sb.Append($"""<text x="72" y="{y + 42}" font-family="{FontMono}" font-size="11" fill="#cbd5e1">{Esc(Trunc(c.AwayStatBacking, 74))}</text>""");
                    }
                    if (!string.IsNullOrWhiteSpace(c.HomeStatBacking))
                    {
                        sb.Append($"""<text x="72" y="{y + 59}" font-family="{FontMono}" font-size="11" fill="#94a3b8">{Esc(Trunc(c.HomeStatBacking, 74))}</text>""");
                    }
                }
                else
                {
                    var detailLines = WrapLines(c.Detail, maxCharsPerLine: 68, maxLines: 2);
                    for (int li = 0; li < detailLines.Count; li++)
                    {
                        sb.Append($"""<text x="72" y="{y + 42 + li * 17}" font-family="{FontSans}" font-size="11.5" fill="#94a3b8">{Esc(detailLines[li])}</text>""");
                    }
                }
            }
        }

        // Right panel: Keys to Watch (all 6 balanced: 3 Away + 3 Home)
        var totalKeys = data.Clash.AwayKeys.Count + data.Clash.HomeKeys.Count;
        var combinedKeys = data.Clash.AwayKeys.Take(3).Concat(data.Clash.HomeKeys.Take(3)).Take(6).ToList();
        sb.Append("""<rect x="614" y="260" width="546" height="290" rx="12" fill="#111827" stroke="#1e293b" stroke-width="1.2" />""");
        sb.Append($"""<text x="634" y="288" font-family="{FontMono}" font-size="13" font-weight="700" fill="#94a3b8">KEYS TO WATCH</text>""");
        if (totalKeys > combinedKeys.Count)
        {
            sb.Append($"""<text x="1142" y="288" text-anchor="end" font-family="{FontMono}" font-size="11" font-weight="700" fill="#64748b">{combinedKeys.Count} OF {totalKeys}</text>""");
        }

        if (combinedKeys.Count == 0)
        {
            sb.Append($"""<text x="634" y="330" font-family="{FontSans}" font-size="14" fill="#64748b">Keys to watch will lock pre-game.</text>""");
        }
        else
        {
            for (int i = 0; i < combinedKeys.Count; i++)
            {
                var k = combinedKeys[i];
                var y = 302 + i * 40;
                var teamColor = string.Equals(k.TeamAbbreviation, data.AwayTeam, StringComparison.OrdinalIgnoreCase)
                    ? matchupColors.First
                    : matchupColors.Second;

                sb.Append($"""<rect x="632" y="{y}" width="510" height="34" rx="7" fill="#0f172a" stroke="#1e293b" stroke-width="1" />""");
                sb.Append($"""<text x="644" y="{y + 21}" font-family="{FontMono}" font-size="11" font-weight="700" fill="{teamColor}">{Esc(k.TeamAbbreviation)}</text>""");
                sb.Append($"""<text x="678" y="{y + 21}" font-family="{FontSans}" font-size="11.5" font-weight="600" fill="#f8fafc">{Esc(Trunc(k.Title, 34))}</text>""");
                sb.Append($"""<text x="1130" y="{y + 21}" text-anchor="end" font-family="{FontMono}" font-size="11" fill="#94a3b8">{Esc(Trunc(k.TargetDescription, 26))}</text>""");
            }
        }

        AppendFooter(sb, data.SiteLabel);
        sb.Append("</svg>");
        return sb.ToString();
    }

    public static string RenderFunStatSvg(FunStatShareCardData data)
    {
        var sb = new StringBuilder(3072);
        BeginSvg(sb, $"{data.Sport.DisplayName()} Fun Stats — {data.CategoryTitle}");

        AppendHeader(
            sb,
            sportLabel: $"{data.Sport.DisplayName()} · FUN STATS LAB",
            dateLabel: data.Season,
            badgeText: "SEASON SPOTLIGHT",
            badgeBg: "#1e3a8a",
            badgeFg: "#bfdbfe",
            modelAccuracy: null);

        sb.Append($"""<text x="44" y="132" font-family="{FontSans}" font-size="30" font-weight="700" fill="#f8fafc">{Esc(Trunc(data.CategoryTitle, 52))}</text>""");
        sb.Append($"""<text x="44" y="160" font-family="{FontSans}" font-size="15" fill="#94a3b8">{Esc(Trunc(data.Subtitle, 100))}</text>""");

        sb.Append("""<rect x="40" y="182" width="1120" height="368" rx="14" fill="#111827" stroke="#1e293b" stroke-width="1.5" />""");

        var rows = data.Rows.Take(5).ToList();
        if (rows.Count == 0)
        {
            sb.Append($"""<text x="70" y="240" font-family="{FontSans}" font-size="16" fill="#64748b">No qualifying entries yet this season.</text>""");
        }
        else
        {
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                var y = 200 + i * 68;
                sb.Append($"""<rect x="60" y="{y}" width="1080" height="58" rx="10" fill="#0f172a" stroke="#1e293b" stroke-width="1" />""");
                sb.Append($"""<text x="82" y="{y + 36}" font-family="{FontMono}" font-size="18" font-weight="700" fill="#38bdf8">{Esc(r.Rank)}</text>""");
                sb.Append($"""<text x="132" y="{y + 27}" font-family="{FontSans}" font-size="17" font-weight="700" fill="#f8fafc">{Esc(Trunc(r.Title, 52))}</text>""");
                sb.Append($"""<text x="132" y="{y + 47}" font-family="{FontSans}" font-size="13" fill="#94a3b8">{Esc(Trunc(r.Detail, 84))}</text>""");
                sb.Append($"""<text x="1116" y="{y + 36}" text-anchor="end" font-family="{FontMono}" font-size="20" font-weight="700" fill="#f8fafc">{Esc(Trunc(r.Stat, 24))}</text>""");
            }
        }

        AppendFooter(sb, data.SiteLabel);
        sb.Append("</svg>");
        return sb.ToString();
    }

    private static void BeginSvg(StringBuilder sb, string title)
    {
        sb.Append($"""<svg xmlns="http://www.w3.org/2000/svg" width="{Width}" height="{Height}" viewBox="0 0 {Width} {Height}">""");
        sb.Append($"<title>{Esc(title)}</title>");
        sb.Append($"""<rect width="{Width}" height="{Height}" fill="#0b1120" />""");
    }

    private static void AppendHeader(
        StringBuilder sb,
        string sportLabel,
        string dateLabel,
        string badgeText,
        string badgeBg,
        string badgeFg,
        SeasonModelAccuracyDto? modelAccuracy)
    {
        sb.Append($"""<text x="44" y="46" font-family="{FontMono}" font-size="14" font-weight="700" fill="#38bdf8">{Esc(sportLabel)}</text>""");
        sb.Append($"""<text x="44" y="70" font-family="{FontSans}" font-size="14" fill="#94a3b8">{Esc(dateLabel)}</text>""");

        var cleanBadge = Trunc(badgeText, 32);
        var pillW = Math.Clamp(cleanBadge.Length * 9 + 40, 130, 320);
        var pillX = 1160 - pillW;
        var pillCenterX = pillX + pillW / 2;

        sb.Append($"""<rect x="{pillX}" y="26" width="{pillW}" height="34" rx="17" fill="{badgeBg}" />""");
        sb.Append($"""<text x="{pillCenterX}" y="48" text-anchor="middle" font-family="{FontMono}" font-size="12" font-weight="700" fill="{badgeFg}">{Esc(cleanBadge)}</text>""");
    }

    private static void AppendTeamBadge(StringBuilder sb, int x, int y, string abbr, TeamColorPalette palette)
    {
        sb.Append($"""<rect x="{x}" y="{y}" width="66" height="66" rx="14" fill="{palette.Primary}" stroke="{palette.Secondary}" stroke-width="2.5" />""");
        sb.Append($"""<text x="{x + 33}" y="{y + 41}" text-anchor="middle" font-family="{FontMono}" font-size="22" font-weight="700" fill="{palette.Text}">{Esc(abbr)}</text>""");
    }

    private static void AppendFooter(StringBuilder sb, string siteLabel)
    {
        sb.Append("""<line x1="40" y1="572" x2="1160" y2="572" stroke="#1e293b" stroke-width="1" />""");
        sb.Append($"""<text x="44" y="602" font-family="{FontMono}" font-size="15" font-weight="700" fill="#f8fafc">{Esc(AppIdentity.Name.ToUpperInvariant())}</text>""");
        sb.Append($"""<text x="156" y="602" font-family="{FontSans}" font-size="13" fill="#94a3b8">No ads · No betting odds · Audited predictions</text>""");
        sb.Append($"""<text x="1156" y="602" text-anchor="end" font-family="{FontMono}" font-size="13" fill="#38bdf8">{Esc(Trunc(siteLabel, 56))}</text>""");
    }

    private static string FormatKeyComparison(GradedKeyConditionDto gk)
    {
        if (!gk.ActualValue.HasValue)
            return gk.ActualDisplay;

        var targetDisplay = ExtractTargetValue(gk.Key.TargetDescription, gk.Key.TargetThreshold);
        var actualDisplay = gk.ActualDisplay.Trim();
        if (!targetDisplay.Contains('.') && actualDisplay.EndsWith(".0", StringComparison.Ordinal))
        {
            actualDisplay = actualDisplay[..^2];
        }

        var actual = gk.ActualValue.Value;
        var target = gk.Key.TargetThreshold;
        var op = gk.Key.GreaterOrEqual
            ? (actual >= target ? "≥" : "<")
            : (actual <= target ? "≤" : ">");

        return $"{actualDisplay} {op} {targetDisplay}";
    }

    private static string ExtractTargetValue(string? targetDescription, double fallbackThreshold)
    {
        if (!string.IsNullOrWhiteSpace(targetDescription))
        {
            var idx = targetDescription.LastIndexOfAny(['≤', '≥', '<', '>']);
            if (idx >= 0 && idx + 1 < targetDescription.Length)
            {
                var value = targetDescription[(idx + 1)..].Trim();
                if (!string.IsNullOrWhiteSpace(value))
                    return value;
            }
        }

        return fallbackThreshold.ToString("0.#", CultureInfo.InvariantCulture);
    }

    private static List<GradedKeyConditionDto> SelectBalancedGradedKeys(
        IReadOnlyList<GradedKeyConditionDto>? gradedKeys,
        string awayTeam,
        string homeTeam,
        int maxTotal)
    {
        if (gradedKeys is null || gradedKeys.Count == 0)
            return [];

        if (gradedKeys.Count <= maxTotal)
            return gradedKeys.ToList();

        var perTeam = maxTotal / 2;
        var away = gradedKeys.Where(k => string.Equals(k.Key.TeamAbbreviation, awayTeam, StringComparison.OrdinalIgnoreCase)).Take(perTeam).ToList();
        var home = gradedKeys.Where(k => string.Equals(k.Key.TeamAbbreviation, homeTeam, StringComparison.OrdinalIgnoreCase)).Take(perTeam).ToList();
        var result = new List<GradedKeyConditionDto>(maxTotal);
        result.AddRange(away);
        result.AddRange(home);

        if (result.Count < maxTotal)
        {
            foreach (var extra in gradedKeys)
            {
                if (result.Count >= maxTotal)
                    break;
                if (!result.Contains(extra))
                    result.Add(extra);
            }
        }

        return result;
    }

    private static List<string> WrapLines(string? text, int maxCharsPerLine, int maxLines)
    {
        var result = new List<string>(maxLines);
        if (string.IsNullOrWhiteSpace(text))
            return result;

        var clean = text.Trim().Replace('\n', ' ').Replace('\r', ' ');
        var words = clean.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var current = new StringBuilder();

        foreach (var word in words)
        {
            if (current.Length == 0)
            {
                current.Append(word);
            }
            else if (current.Length + 1 + word.Length <= maxCharsPerLine)
            {
                current.Append(' ').Append(word);
            }
            else
            {
                if (result.Count + 1 == maxLines)
                {
                    current.Append(' ').Append(word);
                    result.Add(Trunc(current.ToString(), maxCharsPerLine));
                    return result;
                }

                result.Add(current.ToString());
                current.Clear();
                current.Append(word);
            }
        }

        if (current.Length > 0 && result.Count < maxLines)
        {
            result.Add(Trunc(current.ToString(), maxCharsPerLine));
        }

        return result;
    }

    private static string Esc(string? value) =>
        SecurityElement.Escape(value ?? string.Empty) ?? string.Empty;

    private static string Trunc(string? value, int maxLen)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;
        var clean = value.Trim().Replace('\n', ' ').Replace('\r', ' ');
        return clean.Length <= maxLen ? clean : clean[..(maxLen - 1)] + "…";
    }
}
