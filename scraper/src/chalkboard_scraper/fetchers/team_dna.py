"""Compute 30-team NBA DNA stats (efficiency, pace, four factors, shot zones) from ESPN game summaries."""

from __future__ import annotations

import logging
from typing import Any

from nba_api.stats.static import teams as nba_static_teams

from ..config import ScraperConfig
from ..errors import ScraperFatalError
from ..http_client import RateLimitedRequester
from ..storage import ExportManifest, write_json_atomic
from .espn_client import (
    canonical_team_id,
    classify_nba_shot_zone,
    espn_coord_to_nba_loc,
    get_or_fetch_game_summary,
    load_cached_schedule_games,
    normalize_espn_abbr,
)
from .schedule import fetch_schedule

logger = logging.getLogger(__name__)


def _parse_int(val: Any) -> int:
    if val is None or val == "":
        return 0
    try:
        return int(float(str(val)))
    except (TypeError, ValueError):
        return 0


def _parse_pair(val: Any) -> tuple[int, int]:
    s = str(val or "0-0").strip()
    if "-" not in s:
        return 0, 0
    a, b = s.split("-", 1)
    return _parse_int(a), _parse_int(b)


def _ratio_pct(num: float, den: float) -> float | None:
    if den <= 0:
        return None
    return round((num / den) * 100.0, 2)


def _parse_team_box(team_blk: dict[str, Any]) -> dict[str, int]:
    stats = {str(s.get("name") or ""): s.get("displayValue") for s in (team_blk.get("statistics") or [])}
    fgm, fga = _parse_pair(stats.get("fieldGoalsMade-fieldGoalsAttempted"))
    fg3m, fg3a = _parse_pair(stats.get("threePointFieldGoalsMade-threePointFieldGoalsAttempted"))
    ftm, fta = _parse_pair(stats.get("freeThrowsMade-freeThrowsAttempted"))
    oreb = _parse_int(stats.get("offensiveRebounds"))
    dreb = _parse_int(stats.get("defensiveRebounds"))
    ast = _parse_int(stats.get("assists"))
    stl = _parse_int(stats.get("steals"))
    blk = _parse_int(stats.get("blocks"))
    tov = _parse_int(stats.get("totalTurnovers") or stats.get("turnovers"))
    return {
        "fgm": fgm,
        "fga": fga,
        "fg3m": fg3m,
        "fg3a": fg3a,
        "ftm": ftm,
        "fta": fta,
        "oreb": oreb,
        "dreb": dreb,
        "ast": ast,
        "stl": stl,
        "blk": blk,
        "tov": tov,
        "pts": fgm * 2 + fg3m + ftm,
    }


def _zone_profile(zones: dict[str, list[int]]) -> dict[str, float | None]:
    total_fga = sum(v[1] for v in zones.values())

    def _pair(name: str) -> tuple[float | None, float | None]:
        fgm, fga = zones.get(name, [0, 0])
        return _ratio_pct(fga, total_fga), _ratio_pct(fgm, fga)

    rim_f, rim_p = _pair("Restricted Area")
    paint_f, paint_p = _pair("In The Paint (Non-RA)")
    mid_f, mid_p = _pair("Mid-Range")
    lc3 = zones.get("Left Corner 3", [0, 0])
    rc3 = zones.get("Right Corner 3", [0, 0])
    c3_fgm, c3_fga = lc3[0] + rc3[0], lc3[1] + rc3[1]
    atb_f, atb_p = _pair("Above the Break 3")

    return {
        "rim_freq_pct": rim_f,
        "rim_fg_pct": rim_p,
        "paint_non_ra_freq_pct": paint_f,
        "paint_non_ra_fg_pct": paint_p,
        "mid_freq_pct": mid_f,
        "mid_fg_pct": mid_p,
        "corner3_freq_pct": _ratio_pct(c3_fga, total_fga),
        "corner3_fg_pct": _ratio_pct(c3_fgm, c3_fga),
        "atb3_freq_pct": atb_f,
        "atb3_fg_pct": atb_p,
    }


def fetch_team_dna_stats(
    config: ScraperConfig,
    requester: RateLimitedRequester,
    manifest: ExportManifest,
) -> list[dict[str, Any]]:
    """Export `team_dna.json` computed directly from ESPN game box scores and shot coordinates."""
    games = load_cached_schedule_games(config)
    if not games:
        fetch_schedule(config, requester, manifest)
        games = load_cached_schedule_games(config)

    all_teams = {str(t["abbreviation"]).upper(): t for t in nba_static_teams.get_teams()}
    acc: dict[str, dict[str, Any]] = {}
    for abbr, t in all_teams.items():
        acc[abbr] = {
            "team_id": int(t["id"]),
            "team_abbreviation": abbr,
            "team_name": str(t["full_name"]),
            "gp": 0,
            "wins": 0,
            "losses": 0,
            "poss": 0.0,
            "opp_poss": 0.0,
            "off": {k: 0 for k in ("fgm", "fga", "fg3m", "fg3a", "ftm", "fta", "oreb", "dreb", "ast", "stl", "blk", "tov", "pts")},
            "opp": {k: 0 for k in ("fgm", "fga", "fg3m", "fg3a", "ftm", "fta", "oreb", "dreb", "ast", "stl", "blk", "tov", "pts")},
            "off_zones": {},
            "def_zones": {},
        }

    wanted = {abbr.upper() for abbr in config.teams}

    for game in games:
        game_id = game["game_id"]
        home_abbr = str(game.get("home_team_abbreviation") or "").upper()
        away_abbr = str(game.get("away_team_abbreviation") or "").upper()
        if wanted and home_abbr not in wanted and away_abbr not in wanted:
            continue

        summary = get_or_fetch_game_summary(game_id, config, requester, is_final=True)
        if summary is None:
            continue

        team_blocks = (summary.get("boxscore") or {}).get("teams") or []
        if len(team_blocks) != 2:
            continue

        parsed_teams: list[tuple[str, str, dict[str, int]]] = []
        espn_id_to_abbr: dict[str, str] = {}
        for tb in team_blocks:
            ti = tb.get("team") or {}
            abbr = normalize_espn_abbr(ti.get("abbreviation"))
            espn_id = str(ti.get("id") or "").strip()
            if abbr not in acc:
                continue
            espn_id_to_abbr[espn_id] = abbr
            parsed_teams.append((abbr, espn_id, _parse_team_box(tb)))

        if len(parsed_teams) != 2:
            continue

        (abbr_a, _, box_a), (abbr_b, _, box_b) = parsed_teams
        # Standard possession estimate per game.
        poss_a = box_a["fga"] + 0.44 * box_a["fta"] - box_a["oreb"] + box_a["tov"]
        poss_b = box_b["fga"] + 0.44 * box_b["fta"] - box_b["oreb"] + box_b["tov"]

        for my_abbr, my_box, opp_box, my_poss, o_poss in (
            (abbr_a, box_a, box_b, poss_a, poss_b),
            (abbr_b, box_b, box_a, poss_b, poss_a),
        ):
            rec = acc[my_abbr]
            rec["gp"] += 1
            if my_box["pts"] > opp_box["pts"]:
                rec["wins"] += 1
            else:
                rec["losses"] += 1
            rec["poss"] += my_poss
            rec["opp_poss"] += o_poss
            for k in rec["off"]:
                rec["off"][k] += my_box[k]
                rec["opp"][k] += opp_box[k]

        # Accumulate offensive & defensive shot-zone profiles from plays.
        for play in summary.get("plays") or []:
            if not play.get("shootingPlay"):
                continue
            desc = str(play.get("text") or "").lower()
            if "free throw" in desc:
                continue
            loc = espn_coord_to_nba_loc(play.get("coordinate"))
            if loc is None:
                continue
            espn_tid = str((play.get("team") or {}).get("id") or "").strip()
            shooter_abbr = espn_id_to_abbr.get(espn_tid)
            if not shooter_abbr:
                continue
            defender_abbr = abbr_b if shooter_abbr == abbr_a else abbr_a
            is_three = play.get("scoreValue") == 3 or "three point" in desc
            zone_basic, _, _, _ = classify_nba_shot_zone(loc[0], loc[1], is_three)
            made = 1 if play.get("scoringPlay") else 0

            oz = acc[shooter_abbr]["off_zones"].setdefault(zone_basic, [0, 0])
            oz[0] += made
            oz[1] += 1
            dz = acc[defender_abbr]["def_zones"].setdefault(zone_basic, [0, 0])
            dz[0] += made
            dz[1] += 1

    records: list[dict[str, Any]] = []
    for abbr in sorted(acc.keys()):
        r = acc[abbr]
        gp = r["gp"]
        if gp <= 0:
            continue
        o = r["off"]
        d = r["opp"]
        poss = r["poss"]
        opp_poss = r["opp_poss"]

        off_rtg = round((o["pts"] / poss) * 100.0, 2) if poss > 0 else None
        def_rtg = round((d["pts"] / opp_poss) * 100.0, 2) if opp_poss > 0 else None
        net_rtg = round(off_rtg - def_rtg, 2) if off_rtg is not None and def_rtg is not None else None
        pace = round(((poss + opp_poss) / 2.0) / gp, 2)

        efg = _ratio_pct(o["fgm"] + 0.5 * o["fg3m"], o["fga"])
        ts = _ratio_pct(o["pts"], 2.0 * (o["fga"] + 0.44 * o["fta"]))
        ast_pct = _ratio_pct(o["ast"], o["fgm"])
        oreb_pct = _ratio_pct(o["oreb"], o["oreb"] + d["dreb"])
        dreb_pct = _ratio_pct(o["dreb"], o["dreb"] + d["oreb"])
        tov_pct = _ratio_pct(o["tov"], poss)

        opp_efg = _ratio_pct(d["fgm"] + 0.5 * d["fg3m"], d["fga"])

        off_z = _zone_profile(r["off_zones"])
        def_z = _zone_profile(r["def_zones"])

        records.append(
            {
                "team_id": r["team_id"],
                "team_abbreviation": abbr,
                "team_name": r["team_name"],
                "games_played": gp,
                "wins": r["wins"],
                "losses": r["losses"],
                "off_rating": off_rtg,
                "def_rating": def_rtg,
                "net_rating": net_rtg,
                "pace": pace,
                "efg_pct": efg,
                "ts_pct": ts,
                "ast_pct": ast_pct,
                "oreb_pct": oreb_pct,
                "dreb_pct": dreb_pct,
                "tov_pct": tov_pct,
                "pts_per_game": round(o["pts"] / gp, 2),
                "fg3a_rate_pct": _ratio_pct(o["fg3a"], o["fga"]),
                "fg3_pct": _ratio_pct(o["fg3m"], o["fg3a"]),
                "ft_rate_pct": _ratio_pct(o["fta"], o["fga"]),
                "stl_per_game": round(o["stl"] / gp, 2),
                "blk_per_game": round(o["blk"] / gp, 2),
                "opp_pts_per_game": round(d["pts"] / gp, 2),
                "opp_efg_pct": opp_efg,
                "opp_fg3a_rate_pct": _ratio_pct(d["fg3a"], d["fga"]),
                "opp_fg3_pct": _ratio_pct(d["fg3m"], d["fg3a"]),
                "opp_ft_rate_pct": _ratio_pct(d["fta"], d["fga"]),
                "opp_tov_per_game": round(d["tov"] / gp, 2),
                "opp_oreb_per_game": round(d["oreb"] / gp, 2),
                "off_rim_freq_pct": off_z["rim_freq_pct"],
                "off_rim_fg_pct": off_z["rim_fg_pct"],
                "off_paint_non_ra_freq_pct": off_z["paint_non_ra_freq_pct"],
                "off_paint_non_ra_fg_pct": off_z["paint_non_ra_fg_pct"],
                "off_mid_freq_pct": off_z["mid_freq_pct"],
                "off_mid_fg_pct": off_z["mid_fg_pct"],
                "off_corner3_freq_pct": off_z["corner3_freq_pct"],
                "off_corner3_fg_pct": off_z["corner3_fg_pct"],
                "off_atb3_freq_pct": off_z["atb3_freq_pct"],
                "off_atb3_fg_pct": off_z["atb3_fg_pct"],
                "opp_rim_freq_pct": def_z["rim_freq_pct"],
                "opp_rim_fg_pct": def_z["rim_fg_pct"],
                "opp_paint_non_ra_freq_pct": def_z["paint_non_ra_freq_pct"],
                "opp_paint_non_ra_fg_pct": def_z["paint_non_ra_fg_pct"],
                "opp_mid_freq_pct": def_z["mid_freq_pct"],
                "opp_mid_fg_pct": def_z["mid_fg_pct"],
                "opp_corner3_freq_pct": def_z["corner3_freq_pct"],
                "opp_corner3_fg_pct": def_z["corner3_fg_pct"],
                "opp_atb3_freq_pct": def_z["atb3_freq_pct"],
                "opp_atb3_fg_pct": def_z["atb3_fg_pct"],
            }
        )

    if not records:
        raise ScraperFatalError(
            "EMPTY_DATASET",
            "ESPN Team DNA aggregation produced 0 teams; preserving existing team_dna.json.",
        )

    out_path = config.output_dir / "team_dna.json"
    digest, size = write_json_atomic(
        out_path,
        {
            "season": config.season,
            "season_type": config.season_type,
            "teams": records,
        },
    )
    manifest.record_file("team_dna", out_path, len(records), digest, size)
    logger.info("Wrote %d NBA Team DNA profiles to %s", len(records), out_path)
    return records
