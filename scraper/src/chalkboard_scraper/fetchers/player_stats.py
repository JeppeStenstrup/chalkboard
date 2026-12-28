"""Aggregate NBA player game logs and season stats from cached ESPN game summaries."""

from __future__ import annotations

import json
import logging
from typing import Any

from ..config import ScraperConfig
from ..errors import ScraperFatalError
from ..http_client import RateLimitedRequester
from ..storage import ExportManifest, write_json_atomic
from .espn_client import (
    canonical_team_id,
    format_iso_clock,
    get_or_fetch_game_summary,
    load_cached_schedule_games,
    normalize_espn_abbr,
)
from .schedule import fetch_schedule

logger = logging.getLogger(__name__)


def _parse_int(val: Any) -> int:
    if val is None or val == "" or val == "--":
        return 0
    try:
        return int(float(str(val).replace("+", "")))
    except (TypeError, ValueError):
        return 0


def _parse_float(val: Any) -> float:
    if val is None or val == "" or val == "--":
        return 0.0
    s = str(val).strip()
    if ":" in s:
        try:
            m, sec = s.split(":", 1)
            return float(m) + float(sec) / 60.0
        except ValueError:
            return 0.0
    try:
        return float(s.replace("+", ""))
    except (TypeError, ValueError):
        return 0.0


def _parse_made_att(val: Any) -> tuple[int, int]:
    s = str(val or "0-0").strip()
    if "-" not in s:
        return 0, 0
    a, b = s.split("-", 1)
    return _parse_int(a), _parse_int(b)


def _load_player_bio(config: ScraperConfig) -> dict[str, dict[str, Any]]:
    bio_path = config.output_dir / ".espn_player_bio.json"
    if not bio_path.exists():
        return {}
    try:
        data = json.loads(bio_path.read_text(encoding="utf-8"))
        return data if isinstance(data, dict) else {}
    except Exception:
        return {}


def fetch_player_stats(
    config: ScraperConfig,
    requester: RateLimitedRequester,
    manifest: ExportManifest,
) -> tuple[list[dict[str, Any]], list[dict[str, Any]]]:
    """Export `player_season_stats.json` and `player_game_logs.json` from ESPN game summaries."""
    games = load_cached_schedule_games(config)
    if not games:
        fetch_schedule(config, requester, manifest)
        games = load_cached_schedule_games(config)

    bio_by_id = _load_player_bio(config)
    wanted = {abbr.upper() for abbr in config.teams}

    game_logs: list[dict[str, Any]] = []
    # Map (game_id, team_abbreviation) -> team & game context totals for advanced stat formulas.
    game_team_ctx: dict[tuple[str, str], dict[str, float]] = {}
    # Track clutch scoring per player across games from PBP.
    clutch_acc: dict[int, dict[str, Any]] = {}

    for game in games:
        game_id = game["game_id"]
        home_abbr = str(game.get("home_team_abbreviation") or "").upper()
        away_abbr = str(game.get("away_team_abbreviation") or "").upper()
        if wanted and home_abbr not in wanted and away_abbr not in wanted:
            continue

        summary = get_or_fetch_game_summary(game_id, config, requester, is_final=True)
        if summary is None:
            continue

        home_score = game.get("home_score")
        away_score = game.get("away_score")
        game_date = str(game.get("game_date") or "")

        team_totals_this_game: dict[str, dict[str, float]] = {}

        for team_blk in (summary.get("boxscore") or {}).get("players") or []:
            team_info = team_blk.get("team") or {}
            abbr = normalize_espn_abbr(team_info.get("abbreviation"))
            nba_tid = canonical_team_id(abbr)
            if not nba_tid:
                continue

            is_home = abbr == home_abbr
            opp_abbr = away_abbr if is_home else home_abbr
            matchup = f"{abbr} vs. {opp_abbr}" if is_home else f"{abbr} @ {opp_abbr}"
            wl: str | None = None
            if home_score is not None and away_score is not None:
                won = (home_score > away_score) if is_home else (away_score > home_score)
                wl = "W" if won else "L"

            stat_groups = team_blk.get("statistics") or []
            if not stat_groups:
                continue
            grp = stat_groups[0]
            labels = [str(l).upper() for l in (grp.get("labels") or [])]
            label_idx = {lbl: i for i, lbl in enumerate(labels)}

            tm_tot = {
                "min": 0.0,
                "fgm": 0.0,
                "fga": 0.0,
                "ftm": 0.0,
                "fta": 0.0,
                "oreb": 0.0,
                "dreb": 0.0,
                "reb": 0.0,
                "ast": 0.0,
                "tov": 0.0,
                "stl": 0.0,
                "blk": 0.0,
                "pf": 0.0,
                "pts": 0.0,
                "pie_num": 0.0,
            }

            for entry in grp.get("athletes") or []:
                if entry.get("didNotPlay"):
                    continue
                stats_arr = entry.get("stats") or []
                if not stats_arr:
                    continue
                ath = entry.get("athlete") or {}
                pid = _parse_int(ath.get("id"))
                if pid <= 0:
                    continue
                pname = str(ath.get("displayName") or ath.get("shortName") or "").strip()

                def _col(name: str) -> Any:
                    i = label_idx.get(name)
                    return stats_arr[i] if i is not None and i < len(stats_arr) else None

                mins = _parse_float(_col("MIN"))
                if mins <= 0 and _parse_int(_col("PTS")) == 0 and _parse_int(_col("REB")) == 0:
                    continue

                fgm, fga = _parse_made_att(_col("FG"))
                fg3m, fg3a = _parse_made_att(_col("3PT"))
                ftm, fta = _parse_made_att(_col("FT"))
                oreb = _parse_int(_col("OREB"))
                dreb = _parse_int(_col("DREB"))
                reb = _parse_int(_col("REB"))
                ast = _parse_int(_col("AST"))
                tov = _parse_int(_col("TO"))
                stl = _parse_int(_col("STL"))
                blk = _parse_int(_col("BLK"))
                pf = _parse_int(_col("PF"))
                pts = _parse_int(_col("PTS"))
                pm = _parse_int(_col("+/-"))

                tm_tot["min"] += mins
                tm_tot["fgm"] += fgm
                tm_tot["fga"] += fga
                tm_tot["ftm"] += ftm
                tm_tot["fta"] += fta
                tm_tot["oreb"] += oreb
                tm_tot["dreb"] += dreb
                tm_tot["reb"] += reb
                tm_tot["ast"] += ast
                tm_tot["tov"] += tov
                tm_tot["stl"] += stl
                tm_tot["blk"] += blk
                tm_tot["pf"] += pf
                tm_tot["pts"] += pts
                tm_tot["pie_num"] += (
                    pts + fgm + ftm - fga - fta + dreb + 0.5 * oreb + ast + stl + 0.5 * blk - pf - tov
                )

                game_logs.append(
                    {
                        "game_id": game_id,
                        "game_date": game_date,
                        "matchup": matchup,
                        "wl": wl,
                        "player_id": pid,
                        "player_name": pname,
                        "team_id": nba_tid,
                        "team_abbreviation": abbr,
                        "minutes": round(mins, 1),
                        "fgm": fgm,
                        "fga": fga,
                        "fg3m": fg3m,
                        "fg3a": fg3a,
                        "ftm": ftm,
                        "fta": fta,
                        "oreb": oreb,
                        "dreb": dreb,
                        "reb": reb,
                        "ast": ast,
                        "tov": tov,
                        "stl": stl,
                        "blk": blk,
                        "pf": pf,
                        "pts": pts,
                        "plus_minus": pm,
                    }
                )

            team_totals_this_game[abbr] = tm_tot

        if len(team_totals_this_game) == 2:
            abbrs = list(team_totals_this_game.keys())
            for my_abbr, opp_abbr in ((abbrs[0], abbrs[1]), (abbrs[1], abbrs[0])):
                my_t = team_totals_this_game[my_abbr]
                op_t = team_totals_this_game[opp_abbr]
                my_poss = my_t["fga"] + 0.44 * my_t["fta"] - my_t["oreb"] + my_t["tov"]
                op_poss = op_t["fga"] + 0.44 * op_t["fta"] - op_t["oreb"] + op_t["tov"]
                game_team_ctx[(game_id, my_abbr)] = {
                    "tm_min": my_t["min"] if my_t["min"] > 0 else 240.0,
                    "tm_fga": my_t["fga"],
                    "tm_fta": my_t["fta"],
                    "tm_tov": my_t["tov"],
                    "tm_fgm": my_t["fgm"],
                    "tm_pts": my_t["pts"],
                    "opp_pts": op_t["pts"],
                    "tm_poss": my_poss,
                    "opp_poss": op_poss,
                    "gm_reb": my_t["reb"] + op_t["reb"],
                    "gm_pie_den": my_t["pie_num"] + op_t["pie_num"],
                }

        # Accumulate clutch stats from PBP plays (period >= 4, <= 5:00 remaining, margin <= 5).
        last_h, last_a = 0, 0
        clutch_players_this_game: set[int] = set()
        for play in summary.get("plays") or []:
            period = int((play.get("period") or {}).get("number") or 0)
            _, secs_rem = format_iso_clock((play.get("clock") or {}).get("displayValue"))
            if play.get("homeScore") is not None:
                last_h = _parse_int(play.get("homeScore"))
            if play.get("awayScore") is not None:
                last_a = _parse_int(play.get("awayScore"))
            if period < 4 or secs_rem is None or secs_rem > 300.0 or abs(last_h - last_a) > 5:
                continue
            participants = play.get("participants") or []
            if not participants:
                continue
            pid = _parse_int((participants[0].get("athlete") or {}).get("id"))
            if pid <= 0:
                continue
            clutch_players_this_game.add(pid)
            acc = clutch_acc.setdefault(pid, {"games": set(), "pts": 0, "fgm": 0, "fga": 0, "fg3m": 0, "fg3a": 0})
            acc["games"].add(game_id)
            if play.get("shootingPlay"):
                desc = str(play.get("text") or "").lower()
                scored = bool(play.get("scoringPlay"))
                pts_val = _parse_int(play.get("scoreValue"))
                if "free throw" in desc:
                    if scored:
                        acc["pts"] += 1
                else:
                    is_three = pts_val == 3 or "three point" in desc
                    acc["fga"] += 1
                    if is_three:
                        acc["fg3a"] += 1
                    if scored:
                        acc["fgm"] += 1
                        if is_three:
                            acc["fg3m"] += 1
                        acc["pts"] += pts_val or (3 if is_three else 2)

    game_logs.sort(key=lambda r: (r["game_date"], r["game_id"], r["player_id"]), reverse=True)

    # Aggregate season averages from game_logs.
    by_player: dict[int, dict[str, Any]] = {}
    for g in game_logs:
        pid = g["player_id"]
        rec = by_player.get(pid)
        if rec is None:
            rec = {
                "player_id": pid,
                "player_name": g["player_name"],
                "team_id": g["team_id"],
                "team_abbreviation": g["team_abbreviation"],
                "gp": 0,
                "wins": 0,
                "losses": 0,
                "min": 0.0,
                "fgm": 0,
                "fga": 0,
                "fg3m": 0,
                "fg3a": 0,
                "ftm": 0,
                "fta": 0,
                "oreb": 0,
                "dreb": 0,
                "reb": 0,
                "ast": 0,
                "tov": 0,
                "stl": 0,
                "blk": 0,
                "pf": 0,
                "pts": 0,
                "pm": 0,
                "dd2": 0,
                "td3": 0,
                "pie_num": 0.0,
                "ctx_tm_min": 0.0,
                "ctx_tm_fga": 0.0,
                "ctx_tm_fta": 0.0,
                "ctx_tm_tov": 0.0,
                "ctx_tm_fgm": 0.0,
                "ctx_tm_pts": 0.0,
                "ctx_opp_pts": 0.0,
                "ctx_tm_poss": 0.0,
                "ctx_opp_poss": 0.0,
                "ctx_gm_reb": 0.0,
                "ctx_gm_pie_den": 0.0,
            }
            by_player[pid] = rec

        rec["gp"] += 1
        if g["wl"] == "W":
            rec["wins"] += 1
        elif g["wl"] == "L":
            rec["losses"] += 1
        rec["min"] += g["minutes"]
        for k in ("fgm", "fga", "fg3m", "fg3a", "ftm", "fta", "oreb", "dreb", "reb", "ast", "tov", "stl", "blk", "pf", "pts"):
            rec[k] += g[k]
        rec["pm"] += g["plus_minus"]
        rec["pie_num"] += (
            g["pts"] + g["fgm"] + g["ftm"] - g["fga"] - g["fta"]
            + g["dreb"] + 0.5 * g["oreb"] + g["ast"] + g["stl"] + 0.5 * g["blk"]
            - g["pf"] - g["tov"]
        )
        ctx = game_team_ctx.get((g["game_id"], g["team_abbreviation"]))
        if ctx:
            rec["ctx_tm_min"] += ctx["tm_min"]
            rec["ctx_tm_fga"] += ctx["tm_fga"]
            rec["ctx_tm_fta"] += ctx["tm_fta"]
            rec["ctx_tm_tov"] += ctx["tm_tov"]
            rec["ctx_tm_fgm"] += ctx["tm_fgm"]
            rec["ctx_tm_pts"] += ctx["tm_pts"]
            rec["ctx_opp_pts"] += ctx["opp_pts"]
            rec["ctx_tm_poss"] += ctx["tm_poss"]
            rec["ctx_opp_poss"] += ctx["opp_poss"]
            rec["ctx_gm_reb"] += ctx["gm_reb"]
            rec["ctx_gm_pie_den"] += ctx["gm_pie_den"]

        tens = sum(1 for k in ("pts", "reb", "ast", "stl", "blk") if g[k] >= 10)
        if tens >= 2:
            rec["dd2"] += 1
        if tens >= 3:
            rec["td3"] += 1

    season_stats: list[dict[str, Any]] = []
    for pid, r in by_player.items():
        gp = r["gp"]
        if gp <= 0:
            continue
        bio = bio_by_id.get(str(pid), {})
        cl = clutch_acc.get(pid)
        cl_gp = len(cl["games"]) if cl else None

        efg = (r["fgm"] + 0.5 * r["fg3m"]) / r["fga"] if r["fga"] > 0 else None
        tsa = r["fga"] + 0.44 * r["fta"]
        ts = r["pts"] / (2.0 * tsa) if tsa > 0 else None
        ast_to = r["ast"] / r["tov"] if r["tov"] > 0 else (float(r["ast"]) if r["ast"] > 0 else None)

        tm_min_5 = r["ctx_tm_min"] / 5.0
        usg_pct: float | None = None
        ast_pct: float | None = None
        reb_pct: float | None = None
        pie: float | None = None
        pace: float | None = None
        off_rtg: float | None = None
        def_rtg: float | None = None
        net_rtg: float | None = None

        if r["min"] > 0 and tm_min_5 > 0:
            usg_den = r["min"] * (r["ctx_tm_fga"] + 0.44 * r["ctx_tm_fta"] + r["ctx_tm_tov"])
            if usg_den > 0:
                usg_val = ((r["fga"] + 0.44 * r["fta"] + r["tov"]) * tm_min_5) / usg_den
                usg_pct = round(max(0.0, min(0.999, usg_val)), 3)

            ast_den = ((r["min"] / tm_min_5) * r["ctx_tm_fgm"]) - r["fgm"]
            if ast_den > 0:
                ast_pct = round(max(0.0, min(0.999, r["ast"] / ast_den)), 3)

            reb_den = r["min"] * r["ctx_gm_reb"]
            if reb_den > 0:
                reb_pct = round(max(0.0, min(0.999, (r["reb"] * tm_min_5) / reb_den)), 3)

            if r["ctx_gm_pie_den"] > 0:
                pie = round(r["pie_num"] / r["ctx_gm_pie_den"], 3)

            avg_poss_total = (r["ctx_tm_poss"] + r["ctx_opp_poss"]) / 2.0
            if avg_poss_total > 0:
                pace = round(avg_poss_total / gp, 1)
                player_poss = (r["min"] / tm_min_5) * avg_poss_total
                if player_poss >= 10.0 and r["ctx_tm_poss"] > 0 and r["ctx_opp_poss"] > 0:
                    net_val = (r["pm"] / player_poss) * 100.0
                    tm_off = (r["ctx_tm_pts"] / r["ctx_tm_poss"]) * 100.0
                    tm_def = (r["ctx_opp_pts"] / r["ctx_opp_poss"]) * 100.0
                    delta = net_val - (tm_off - tm_def)
                    net_rtg = round(net_val, 1)
                    off_rtg = round(tm_off + 0.5 * delta, 1)
                    def_rtg = round(tm_def - 0.5 * delta, 1)

        season_stats.append(
            {
                "player_id": pid,
                "player_name": r["player_name"],
                "team_id": r["team_id"],
                "team_abbreviation": r["team_abbreviation"],
                "age": bio.get("age"),
                "games_played": gp,
                "wins": r["wins"],
                "losses": r["losses"],
                "win_pct": round(r["wins"] / gp, 3),
                "minutes_per_game": round(r["min"] / gp, 1),
                "fgm": round(r["fgm"] / gp, 1),
                "fga": round(r["fga"] / gp, 1),
                "fg_pct": round(r["fgm"] / r["fga"], 3) if r["fga"] > 0 else None,
                "fg3m": round(r["fg3m"] / gp, 1),
                "fg3a": round(r["fg3a"] / gp, 1),
                "fg3_pct": round(r["fg3m"] / r["fg3a"], 3) if r["fg3a"] > 0 else None,
                "ftm": round(r["ftm"] / gp, 1),
                "fta": round(r["fta"] / gp, 1),
                "ft_pct": round(r["ftm"] / r["fta"], 3) if r["fta"] > 0 else None,
                "oreb": round(r["oreb"] / gp, 1),
                "dreb": round(r["dreb"] / gp, 1),
                "reb": round(r["reb"] / gp, 1),
                "ast": round(r["ast"] / gp, 1),
                "tov": round(r["tov"] / gp, 1),
                "stl": round(r["stl"] / gp, 1),
                "blk": round(r["blk"] / gp, 1),
                "pf": round(r["pf"] / gp, 1),
                "pts": round(r["pts"] / gp, 1),
                "plus_minus": round(r["pm"] / gp, 1),
                "double_doubles": r["dd2"],
                "triple_doubles": r["td3"],
                "off_rating": off_rtg,
                "def_rating": def_rtg,
                "net_rating": net_rtg,
                "ast_pct": ast_pct,
                "ast_to_ratio": round(ast_to, 2) if ast_to is not None else None,
                "reb_pct": reb_pct,
                "efg_pct": round(efg, 3) if efg is not None else None,
                "ts_pct": round(ts, 3) if ts is not None else None,
                "usg_pct": usg_pct,
                "pace": pace,
                "pie": pie,
                "clutch_gp": cl_gp,
                "clutch_min": None,
                "clutch_pts": round(cl["pts"] / cl_gp, 1) if cl and cl_gp else None,
                "clutch_fg_pct": round(cl["fgm"] / cl["fga"], 3) if cl and cl["fga"] > 0 else None,
                "clutch_fg3_pct": round(cl["fg3m"] / cl["fg3a"], 3) if cl and cl["fg3a"] > 0 else None,
                "clutch_plus_minus": None,
                "height": bio.get("height"),
                "weight": bio.get("weight"),
                "college": bio.get("college"),
                "country": bio.get("country"),
                "draft_year": bio.get("draft_year"),
                "draft_round": bio.get("draft_round"),
                "draft_number": bio.get("draft_number"),
            }
        )

    season_stats.sort(key=lambda r: (-r["pts"], r["player_name"]))
    if not season_stats or not game_logs:
        raise ScraperFatalError(
            "EMPTY_DATASET",
            "ESPN player stats aggregation produced 0 records; preserving existing files.",
        )

    season_path = config.output_dir / "player_season_stats.json"
    digest, size = write_json_atomic(
        season_path,
        {
            "season": config.season,
            "season_type": config.season_type,
            "players": season_stats,
        },
    )
    manifest.record_file("player_season_stats", season_path, len(season_stats), digest, size)
    logger.info("Wrote %d player season stat records to %s", len(season_stats), season_path)

    logs_path = config.output_dir / "player_game_logs.json"
    digest, size = write_json_atomic(
        logs_path,
        {
            "season": config.season,
            "season_type": config.season_type,
            "logs": game_logs,
        },
    )
    manifest.record_file("player_game_logs", logs_path, len(game_logs), digest, size)
    logger.info("Wrote %d player game logs to %s", len(game_logs), logs_path)

    return season_stats, game_logs
