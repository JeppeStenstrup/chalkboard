using System.Text.RegularExpressions;

namespace Chalkboard.Core.Nba;

public readonly record struct GlossaryTextSegment(string Text, string? Description);

public static partial class BasketballGlossary
{
    private static readonly Dictionary<string, string> Terms = new(StringComparer.OrdinalIgnoreCase)
    {
        // Basic / Traditional
        ["GP"] = "Games Played this season.",
        ["W"] = "Team wins in games the player appeared in.",
        ["L"] = "Team losses in games the player appeared in.",
        ["W%"] = "Winning percentage in games the player appeared in.",
        ["MIN"] = "Minutes Played per game (MPG).",
        ["MPG"] = "Minutes Played per game.",
        ["PTS"] = "Points scored per game (or in a single game).",
        ["OPP PTS"] = "Opponent Points Allowed per game (lower is better defense).",
        ["DIFF"] = "Average Point Differential per game (PTS scored minus OPP PTS allowed).",
        ["PPG"] = "Points Per Game.",
        ["pts/g"] = "Points Per Game on this play type.",
        ["REB"] = "Total Rebounds per game (offensive + defensive).",
        ["RPG"] = "Rebounds Per Game.",
        ["OREB"] = "Offensive Rebounds per game (rebounds grabbed on missed teammate/own shots).",
        ["DREB"] = "Defensive Rebounds per game (rebounds grabbed on missed opponent shots).",
        ["AST"] = "Assists per game (passes leading directly to a made basket).",
        ["APG"] = "Assists Per Game.",
        ["STL"] = "Steals per game (live-ball turnovers forced from the opponent).",
        ["BLK"] = "Blocks per game (opponent shot attempts deflected).",
        ["STOCKS"] = "Steals + Blocks combined (total defensive disruption events).",
        ["STL+BLK"] = "Steals + Blocks combined ('Stocks').",
        ["TOV"] = "Turnovers per game (possessions lost to the opponent without a shot).",
        ["PF"] = "Personal Fouls committed per game.",
        ["+/-"] = "Plus-Minus: team point differential while this player is on the court.",
        ["DD"] = "Double-Double: 10+ in at least two of PTS, REB, AST, STL, BLK.",
        ["DD2"] = "Double-Doubles: games with 10+ in at least two of PTS, REB, AST, STL, BLK.",
        ["TD3"] = "Triple-Doubles: games with 10+ in at least three of PTS, REB, AST, STL, BLK.",

        // Shooting & Efficiency
        ["FGM"] = "Field Goals Made per game (2-pointers + 3-pointers combined).",
        ["FGA"] = "Field Goals Attempted per game.",
        ["FG"] = "Field Goals (2-pointers + 3-pointers combined).",
        ["FG%"] = "Field Goal Percentage (FGM divided by FGA).",
        ["3PM"] = "3-Point Field Goals Made per game.",
        ["3PA"] = "3-Point Field Goals Attempted per game.",
        ["3PT"] = "3-Point Field Goals.",
        ["3P"] = "3-Point Field Goals.",
        ["3P%"] = "3-Point Shooting Percentage (3PM divided by 3PA).",
        ["FTM"] = "Free Throws Made per game.",
        ["FTA"] = "Free Throws Attempted per game.",
        ["FT%"] = "Free Throw Percentage (FTM divided by FTA).",
        ["FTA/FGA"] = "Free Throw Rate: Free Throw Attempts per Field Goal Attempt (measures how often a scorer draws fouls).",
        ["eFG%"] = "Effective Field Goal %: adjusts FG% for 3-pointers being worth 1.5× a 2-pointer. Formula: (FGM + 0.5 × 3PM) / FGA.",
        ["eFG"] = "Effective Field Goal %: adjusts FG% for 3-pointers being worth 1.5× a 2-pointer.",
        ["TS%"] = "True Shooting %: overall scoring efficiency accounting for 2PT, 3PT, and free throws.",
        ["TS"] = "True Shooting %: overall scoring efficiency accounting for 2PT, 3PT, and free throws.",

        // Advanced
        ["OffRtg"] = "Offensive Rating: team points scored per 100 possessions while this player is on the court.",
        ["DefRtg"] = "Defensive Rating: opponent points allowed per 100 possessions while on the court (lower is better).",
        ["NetRtg"] = "Net Rating (OffRtg − DefRtg): point differential per 100 possessions while on the court.",
        ["USG%"] = "Usage %: percentage of team plays finished by this player (FGA, FTA, or TOV) while on the floor.",
        ["USG"] = "Usage %: percentage of team plays finished by this player (FGA, FTA, or TOV) while on the floor.",
        ["AST%"] = "Assist %: percentage of teammate field goals assisted by this player while on the court.",
        ["AST/TO"] = "Assist-to-Turnover Ratio: assists divided by turnovers (higher = cleaner ball security).",
        ["REB%"] = "Rebound %: percentage of available rebounds grabbed by this player while on the court.",
        ["PACE"] = "Pace: estimated number of possessions per 48 minutes while this player is on the court.",
        ["PIE%"] = "Player Impact Estimate: player's share of total statistical events in games they play.",
        ["PIE"] = "Player Impact Estimate: player's share of total statistical events in games they play.",
        ["GmSc"] = "John Hollinger Game Score: single-game box-score productivity rating (~10 is average, 40+ is historic).",

        // Clutch
        ["Clutch"] = "Last 5 minutes of the 4th quarter or overtime when the score is within 5 points.",
        ["Clutch GP"] = "Games with clutch time (last 5 minutes of 4Q/OT, score within 5 points).",
        ["Clutch PTS"] = "Points per clutch game (last 5 minutes, score within 5 points).",
        ["Clutch FG%"] = "Field Goal % during clutch time.",
        ["Clutch 3P%"] = "3-Point % during clutch time.",
        ["Clutch +/-"] = "Average Plus-Minus during clutch time.",

        // Synergy / Play-Types & Film Study
        ["Freq"] = "Frequency %: share of a team's or player's total possessions spent running this play type.",
        ["PPP"] = "Points Per Possession: average points scored each time a possession ends in this play type (1.00+ is strong).",
        ["%ile"] = "League Percentile: percentage of NBA teams/players this team/player outperforms in PPP.",
        ["poss/g"] = "Possessions Per Game finished with this play type.",
        ["PBP"] = "Play-by-Play: chronological event log of every shot, foul, rebound, and turnover in a game.",
        ["PnR"] = "Pick-and-Roll: an on-ball screen set for the ball handler, with the screener rolling to the rim or popping.",
        ["DHO"] = "Dribble Hand-Off: ball handler dribbles toward a teammate and hands the ball off while acting as a screen.",
        ["ICE"] = "Side pick-and-roll defensive coverage that forces the ball handler toward the sideline and away from the screen.",
        ["NYK"] = "New York Knicks",
        ["SM-2"] = "SuperMemo-2 Spaced Repetition algorithm: schedules play-recognition reviews right before you're likely to forget them.",

        // Spatial / Process vs. Luck / Daily Loop
        ["xEFG%"] = "Expected Effective Field Goal %: shot quality baseline computed from league-average FG% in each court zone.",
        ["xEFG"] = "Expected Effective Field Goal %: shot quality baseline computed from league-average FG% in each court zone.",
        ["xFG"] = "Expected Field Goal Points: points expected from shot locations using league-average zone FG% (Process).",
        ["xFG PTS"] = "Expected Field Goal Points: points expected from shot locations using league-average zone FG% (Process).",
        ["FT"] = "Free Throws made (1 point each).",
        ["AST PTS"] = "Points created directly via assists.",
        ["TOV%"] = "Turnover %: estimated percentage of team possessions ending in a turnover (lower is better).",
        ["OREB%"] = "Offensive Rebound %: percentage of available offensive rebounds grabbed by this team.",
        ["FTr"] = "Free Throw Rate (FTA / FGA): how frequently a team gets to the free-throw line relative to shot attempts.",
        ["2nd Ch"] = "Second-Chance Points: points scored on the same possession after an offensive rebound.",
        ["POT"] = "Points Off Turnovers: points scored immediately following an opponent turnover.",
        ["IQR"] = "Interquartile Range (P20–P80): typical scoring band separating steady anchors from boom/bust scorers.",
        ["Pot AST"] = "Potential Assists per game: passes to a teammate who shoots within 1 dribble (regardless of make or miss).",
        ["2nd AST"] = "Secondary ('Hockey') Assists per game: the pass leading directly to the assist pass.",
        ["AST/Pass"] = "Assist-to-Pass %: share of a player's total passes that directly result in an assist.",
        ["ATO"] = "After-Timeout: the first offensive possession immediately following a called timeout.",
        ["B2B"] = "Back-to-Back: second game played on consecutive calendar days.",
        ["H2H"] = "Head-to-Head: direct season matchup record between these two teams.",
        ["L10"] = "Last 10 Games: team or player performance over the 10 most recent games.",
        ["Off"] = "Offense: offensive efficiency and shot profile.",
        ["Def"] = "Defense: defensive efficiency and shooting percentages allowed.",
        ["Proj"] = "Projected FG%: expected shooting percentage combining offense skill vs. opponent defense.",
        ["pts/100"] = "Points per 100 Field Goal Attempts: volume-weighted spatial matchup edge.",
        ["vs lg"] = "Versus League Average: percentage-point difference compared to the NBA baseline.",
        ["lg"] = "League Average: NBA-wide baseline across all 30 teams.",
        ["w/o"] = "Without: team or player stats in games this injured player missed.",
        ["Q1"] = "1st Quarter (12 minutes).",
        ["Q2"] = "2nd Quarter (12 minutes).",
        ["Q3"] = "3rd Quarter (12 minutes).",
        ["Q4"] = "4th Quarter (12 minutes).",
        ["OT"] = "Overtime (5-minute extra period).",
        ["Opp"] = "Opponent.",
        ["OPP"] = "Opponent.",
        ["Inj"] = "Injuries listed on the official NBA injury report.",
        ["S"] = "Starter: on the court at the start of the 1st quarter.",
        ["C"] = "Closer: on the court at the final buzzer.",
        ["NBA"] = "National Basketball Association.",
        ["NET"] = "Net margin or difference between the two teams.",

        // Fun Stats & Shooting Clubs
        ["50/40/90"] = "Elite shooting club: 50%+ Field Goal % (FG%), 40%+ Three-Point % (3P%), and 90%+ Free Throw % (FT%) in a season.",
        ["50 / 40 / 90"] = "Elite shooting club: 50%+ Field Goal % (FG%), 40%+ Three-Point % (3P%), and 90%+ Free Throw % (FT%) in a season.",
        ["48/38/88+"] = "Near-miss threshold for the 50/40/90 club: at least 48% FG%, 38% 3P%, and 88% FT%.",
        ["25/5/5"] = "Elite all-around production: averaging at least 25 Points (PPG), 5 Rebounds (RPG), and 5 Assists (APG) per game.",
        ["25 / 5 / 5"] = "Elite all-around production: averaging at least 25 Points (PPG), 5 Rebounds (RPG), and 5 Assists (APG) per game.",
        ["5×5"] = "Ultra-rare single-game box score with at least 5 in all five major categories: Points, Rebounds, Assists, Steals, and Blocks.",
        ["5x5"] = "Ultra-rare single-game box score with at least 5 in all five major categories: Points, Rebounds, Assists, Steals, and Blocks.",
        ["20/20"] = "Dominant single-game box score with 20+ Points alongside 20+ Rebounds or 20+ Assists.",
        ["Hollinger Game Score"] = "John Hollinger's single-game productivity metric combining points, shooting efficiency, rebounds, assists, steals, blocks, fouls, and turnovers (~10 is average, 40+ is historic).",
        ["Sombor Double"] = "Finishing a game 1 rebound or 1 assist shy of a triple-double (named after Nikola Jokić's hometown, Sombor).",
        ["Cardio Game"] = "Playing 25+ minutes while recording 2 or fewer combined Points, Rebounds, Assists, Steals, and Blocks (often called a 'Tony Snell').",
        ["FGA/g"] = "Field Goal Attempts per game.",
        ["FTA/g"] = "Free Throw Attempts per game.",

        // All 30 NBA Team Abbreviations
        ["ATL"] = "Atlanta Hawks",
        ["BKN"] = "Brooklyn Nets",
        ["BOS"] = "Boston Celtics",
        ["CHA"] = "Charlotte Hornets",
        ["CHI"] = "Chicago Bulls",
        ["CLE"] = "Cleveland Cavaliers",
        ["DAL"] = "Dallas Mavericks",
        ["DEN"] = "Denver Nuggets",
        ["DET"] = "Detroit Pistons",
        ["GSW"] = "Golden State Warriors",
        ["HOU"] = "Houston Rockets",
        ["IND"] = "Indiana Pacers",
        ["LAC"] = "LA Clippers",
        ["LAL"] = "Los Angeles Lakers",
        ["MEM"] = "Memphis Grizzlies",
        ["MIA"] = "Miami Heat",
        ["MIL"] = "Milwaukee Bucks",
        ["MIN"] = "Minutes Played (or Minnesota Timberwolves in team context).",
        ["NOP"] = "New Orleans Pelicans",
        ["OKC"] = "Oklahoma City Thunder",
        ["ORL"] = "Orlando Magic",
        ["PHI"] = "Philadelphia 76ers",
        ["PHX"] = "Phoenix Suns",
        ["POR"] = "Portland Trail Blazers",
        ["SAC"] = "Sacramento Kings",
        ["SAS"] = "San Antonio Spurs",
        ["TOR"] = "Toronto Raptors",
        ["UTA"] = "Utah Jazz",
        ["WAS"] = "Washington Wizards"
    };

    [GeneratedRegex(
        @"(?<![A-Za-z0-9%+/])(50/40/90|48/38/88\+|25/5/5|20/20|5×5|5x5|FGA/g|FTA/g|FTA/FGA|AST/TO|OffRtg|DefRtg|NetRtg|STOCKS|Clutch|poss/g|pts/g|pts/100|xEFG%|eFG%|TS%|USG%|AST%|REB%|PIE%|TOV%|OREB%|FG%|3P%|FT%|GmSc|OREB|DREB|PPG|RPG|APG|MPG|PTS|REB|AST|STL|BLK|TOV|FGM|FGA|3PM|3PA|3PT|FTM|FTA|DD2|TD3|PPP|Freq|%ile|xEFG|xFG|ATO|B2B|H2H|L10|FTr|MIN|eFG|USG|PIE|FG|GP|TS|PF|DD|3P|\+/-)(?![A-Za-z0-9%])")]
    private static partial Regex AbbreviationRegex();

    public static string? Describe(string? term)
    {
        if (string.IsNullOrWhiteSpace(term))
        {
            return null;
        }

        return Terms.TryGetValue(term.Trim(), out var desc) ? desc : null;
    }

    public static IReadOnlyList<GlossaryTextSegment> Tokenize(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return [];
        }

        var matches = AbbreviationRegex().Matches(text);
        if (matches.Count == 0)
        {
            return [new GlossaryTextSegment(text, null)];
        }

        var segments = new List<GlossaryTextSegment>(matches.Count * 2 + 1);
        var cursor = 0;

        foreach (Match match in matches)
        {
            if (match.Index > cursor)
            {
                segments.Add(new GlossaryTextSegment(text[cursor..match.Index], null));
            }

            segments.Add(new GlossaryTextSegment(match.Value, Describe(match.Value)));
            cursor = match.Index + match.Length;
        }

        if (cursor < text.Length)
        {
            segments.Add(new GlossaryTextSegment(text[cursor..], null));
        }

        return segments;
    }
}
