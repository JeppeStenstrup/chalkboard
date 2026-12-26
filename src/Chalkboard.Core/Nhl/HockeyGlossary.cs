using System.Text.RegularExpressions;
using Chalkboard.Core.Nba;

namespace Chalkboard.Core.Nhl;

public static partial class HockeyGlossary
{
    private static readonly Dictionary<string, string> Terms = new(StringComparer.OrdinalIgnoreCase)
    {
        // Standings & Team
        ["GP"] = "Games Played this season.",
        ["W"] = "Regulation, Overtime, or Shootout Wins.",
        ["L"] = "Regulation Losses (0 points).",
        ["OTL"] = "Overtime or Shootout Losses (1 point).",
        ["PTS"] = "Standings Points (2 pts per win, 1 pt per OTL) or Skater Points (Goals + Assists).",
        ["P%"] = "Points Percentage: standings points divided by maximum possible points (2 × GP).",
        ["GF"] = "Goals For (total goals scored).",
        ["GA"] = "Goals Against (total goals allowed).",
        ["GF/G"] = "Goals For Per Game.",
        ["GA/G"] = "Goals Against Per Game.",
        ["SF/G"] = "Shots on Goal For Per Game.",
        ["SA/G"] = "Shots on Goal Against Per Game.",
        ["DIFF"] = "Goal Differential (GF − GA).",
        ["GD"] = "Goal Differential (GF − GA).",
        ["PP%"] = "Power Play Percentage: percentage of power-play opportunities resulting in a goal.",
        ["PK%"] = "Penalty Kill Percentage: percentage of opponent power plays killed without allowing a goal.",
        ["FO%"] = "Faceoff Win Percentage.",
        ["L10"] = "Last 10 Games record.",
        ["STRK"] = "Current win/loss streak.",
        ["PDO"] = "Team Shooting % + Team Save % (expressed on a 100.0 scale; ~100.0 is neutral puck luck).",

        // Skaters
        ["G"] = "Goals scored.",
        ["A"] = "Assists (Primary + Secondary).",
        ["+/-"] = "Plus-Minus: even-strength/shorthanded goal differential while on the ice.",
        ["PIM"] = "Penalty Minutes.",
        ["PPG"] = "Power-Play Goals scored.",
        ["SHG"] = "Shorthanded Goals scored.",
        ["GWG"] = "Game-Winning Goals.",
        ["OTG"] = "Overtime Goals.",
        ["SOG"] = "Shots on Goal.",
        ["SH%"] = "Shooting Percentage: Goals divided by Shots on Goal.",
        ["TOI"] = "Time on Ice.",
        ["TOI/G"] = "Average Time on Ice per game.",
        ["HIT"] = "Body Checks delivered.",
        ["BLK"] = "Blocked Shots.",

        // Goalies
        ["GS"] = "Games Started.",
        ["SV%"] = "Save Percentage: Saves divided by Shots Against (.910+ is strong).",
        ["GAA"] = "Goals Against Average: goals allowed per 60 minutes of ice time.",
        ["SA"] = "Shots Against.",
        ["SV"] = "Saves made.",
        ["SO"] = "Shutouts (0 goals allowed in a full game).",

        // Spatial & Expected Goals
        ["xG"] = "Expected Goals: shot quality estimate based on rink danger zone, shot type, and strength state.",
        ["xGF"] = "Expected Goals For.",
        ["xGA"] = "Expected Goals Against.",
        ["xSH%"] = "Expected Shooting %: expected goals divided by shots on goal.",
        ["GSAx"] = "Goals Saved Above Expected: Expected Goals Against minus Actual Goals Against (positive = goalie outperforming shot quality).",
        ["5v5"] = "Even strength (5 skaters + 1 goalie vs 5 skaters + 1 goalie).",
        ["PP"] = "Power Play (man advantage).",
        ["SH"] = "Shorthanded (penalty kill).",
        ["EN"] = "Empty Net (goalie pulled for an extra attacker).",
        ["PBP"] = "Play-by-Play event log.",
        ["B2B"] = "Back-to-Back: second game on consecutive calendar days.",
        ["H2H"] = "Head-to-Head season series.",
        ["P1"] = "1st Period (20 minutes).",
        ["P2"] = "2nd Period (20 minutes).",
        ["P3"] = "3rd Period (20 minutes).",
        ["OT"] = "Overtime.",

        // All 32 NHL Team Abbreviations
        ["ANA"] = "Anaheim Ducks",
        ["BOS"] = "Boston Bruins",
        ["BUF"] = "Buffalo Sabres",
        ["CGY"] = "Calgary Flames",
        ["CAR"] = "Carolina Hurricanes",
        ["CHI"] = "Chicago Blackhawks",
        ["COL"] = "Colorado Avalanche",
        ["CBJ"] = "Columbus Blue Jackets",
        ["DAL"] = "Dallas Stars",
        ["DET"] = "Detroit Red Wings",
        ["EDM"] = "Edmonton Oilers",
        ["FLA"] = "Florida Panthers",
        ["LAK"] = "Los Angeles Kings",
        ["MIN"] = "Minnesota Wild",
        ["MTL"] = "Montréal Canadiens",
        ["NSH"] = "Nashville Predators",
        ["NJD"] = "New Jersey Devils",
        ["NYI"] = "New York Islanders",
        ["NYR"] = "New York Rangers",
        ["OTT"] = "Ottawa Senators",
        ["PHI"] = "Philadelphia Flyers",
        ["PIT"] = "Pittsburgh Penguins",
        ["SJS"] = "San Jose Sharks",
        ["SEA"] = "Seattle Kraken",
        ["STL"] = "St. Louis Blues",
        ["TBL"] = "Tampa Bay Lightning",
        ["TOR"] = "Toronto Maple Leafs",
        ["UTA"] = "Utah Hockey Club",
        ["VAN"] = "Vancouver Canucks",
        ["VGK"] = "Vegas Golden Knights",
        ["WSH"] = "Washington Capitals",
        ["WPG"] = "Winnipeg Jets"
    };

    [GeneratedRegex(
        @"(?<![A-Za-z0-9%+/])(TOI/G|GF/G|GA/G|SF/G|SA/G|GSAx|xSH%|xGF|xGA|OTL|PPG|SHG|GWG|OTG|SOG|PIM|GAA|PDO|STRK|DIFF|PP%|PK%|FO%|SH%|SV%|P%|5v5|L10|B2B|H2H|PBP|PTS|TOI|HIT|BLK|xG|GF|GA|SF|SA|SV|SO|GS|GP|PP|SH|EN|P1|P2|P3|OT|W|L|G|A|\+/-)(?![A-Za-z0-9%])")]
    private static partial Regex AbbreviationRegex();

    public static string? Describe(string? term) =>
        string.IsNullOrWhiteSpace(term) ? null : Terms.GetValueOrDefault(term.Trim());

    public static IReadOnlyList<GlossaryTextSegment> Tokenize(string? text)
    {
        if (string.IsNullOrEmpty(text))
            return [];

        var matches = AbbreviationRegex().Matches(text);
        if (matches.Count == 0)
            return [new GlossaryTextSegment(text, null)];

        var segments = new List<GlossaryTextSegment>(matches.Count * 2 + 1);
        var cursor = 0;

        foreach (Match match in matches)
        {
            if (match.Index > cursor)
                segments.Add(new GlossaryTextSegment(text[cursor..match.Index], null));

            segments.Add(new GlossaryTextSegment(match.Value, Describe(match.Value)));
            cursor = match.Index + match.Length;
        }

        if (cursor < text.Length)
            segments.Add(new GlossaryTextSegment(text[cursor..], null));

        return segments;
    }
}
