"""Fetch NHL per-game skater and goalie logs incrementally via api-web.nhle.com boxscore."""

from __future__ import annotations

import json
import logging
from typing import Any

import requests

from ...config import ScraperConfig
from ...http_client import RateLimitedRequester
from ...storage import ExportManifest, write_json_atomic
from .teams import NHL_HEADERS, NHL_WEB_BASE, _float_or_none, _int, _localized

logger = logging.getLogger(__name__)

DEFAULT_MAX_BOXSCORE_GAMES_PER_RUN = 150


def _pct_100(val: Any) -> float | None:
    f = _float_or_none(val)
    if f is None:
        return None
    return round(f * 100.0, 2) if 0.0 <= f <= 1.0 else round(f, 2)


def _parse_toi_seconds(toi: Any) -> int:
    s = str(toi or "").strip()
    if ":" not in s:
        return _int(toi)
    parts = s.split(":", 1)
    try:
        return int(parts[0]) * 60 + int(parts[1])
    except ValueError:
        return 0


def _get_json(session: requests.Session, url: str, timeout: int) -> dict[str, Any]:
    resp = session.get(url, timeout=timeout)
    resp.raise_for_status()
    return resp.json()


def _load_existing_logs(path: Any) -> tuple[dict[tuple[str, int], dict[str, Any]], set[str]]:
    if not path.exists():
        return {}, set()
    try:
        payload = json.loads(path.read_text(encoding="utf-8"))
        existing: dict[tuple[str, int], dict[str, Any]] = {}
        game_ids: set[str] = set()
        for item in payload.get("logs", []) or []:
            gid = str(item.get("game_id") or "").strip()
            pid = _int(item.get("player_id"))
            if gid and pid > 0:
                existing[(gid, pid)] = item
                game_ids.add(gid)
        return existing, game_ids
    except Exception:
        return {}, set()


def _load_completed_games(config: ScraperConfig) -> list[dict[str, Any]]:
    sched_path = config.output_dir / "schedule.json"
    if not sched_path.exists():
        logger.warning("schedule.json not found at %s; skipping boxscore game logs.", sched_path)
        return []
    try:
        payload = json.loads(sched_path.read_text(encoding="utf-8"))
    except Exception as exc:
        logger.warning("Failed to parse schedule.json (%s); skipping boxscore game logs.", exc)
        return []

    wanted = {t.upper() for t in config.teams}
    completed: list[dict[str, Any]] = []
    for g in payload.get("games", []) or []:
        if _int(g.get("game_status")) != 3:
            continue
        home_abbr = str(g.get("home_team_abbreviation") or "").upper()
        away_abbr = str(g.get("away_team_abbreviation") or "").upper()
        if wanted and home_abbr not in wanted and away_abbr not in wanted:
            continue
        gid = str(g.get("game_id") or "").strip()
        if gid:
            completed.append(g)

    completed.sort(
        key=lambda r: (str(r.get("game_date") or ""), str(r.get("game_id") or "")),
        reverse=True,
    )
    return completed


def fetch_nhl_game_logs(
    config: ScraperConfig,
    requester: RateLimitedRequester,
    manifest: ExportManifest,
) -> tuple[list[dict[str, Any]], list[dict[str, Any]]]:
    """Export `skater_game_logs.json` and `goalie_game_logs.json` incrementally from boxscore."""
    session = requests.Session()
    session.headers.update(NHL_HEADERS)

    skaters_path = config.output_dir / "skater_game_logs.json"
    goalies_path = config.output_dir / "goalie_game_logs.json"
    merged_skaters, skater_gids = _load_existing_logs(skaters_path)
    merged_goalies, goalie_gids = _load_existing_logs(goalies_path)
    synced_game_ids = skater_gids & goalie_gids

    completed_games = _load_completed_games(config)
    unsynced = [g for g in completed_games if str(g.get("game_id") or "") not in synced_game_ids]
    cap = config.max_games if config.max_games is not None else DEFAULT_MAX_BOXSCORE_GAMES_PER_RUN
    to_fetch = unsynced if cap < 0 else unsynced[:cap]

    logger.info(
        "Fetching NHL boxscore game logs for %d unsynced completed games (of %d unsynced, %d total completed)...",
        len(to_fetch),
        len(unsynced),
        len(completed_games),
    )

    for g in to_fetch:
        gid = str(g.get("game_id") or "").strip()
        game_date = str(g.get("game_date") or "")[:10]
        home_abbr = str(g.get("home_team_abbreviation") or "").upper()
        away_abbr = str(g.get("away_team_abbreviation") or "").upper()
        if not gid or not home_abbr or not away_abbr:
            continue

        try:
            bs = requester.execute(
                f"NHL.Boxscore({gid})",
                lambda game_id=gid: _get_json(
                    session,
                    f"{NHL_WEB_BASE}/gamecenter/{game_id}/boxscore",
                    config.timeout_seconds,
                ),
            )
        except Exception as exc:
            logger.warning("Failed to fetch NHL boxscore for game %s (%s); skipping.", gid, exc)
            continue

        pbg = bs.get("playerByGameStats") or {}
        sides = [
            ("awayTeam", away_abbr, home_abbr, False),
            ("homeTeam", home_abbr, away_abbr, True),
        ]

        for side_key, team_abbr, opp_abbr, is_home in sides:
            team_stats = pbg.get(side_key) or {}
            for group_key in ("forwards", "defense"):
                for p in team_stats.get(group_key) or []:
                    pid = _int(p.get("playerId"))
                    if pid <= 0:
                        continue
                    merged_skaters[(gid, pid)] = {
                        "game_id": gid,
                        "game_date": game_date,
                        "player_id": pid,
                        "player_name": _localized(p.get("name")),
                        "team_abbreviation": team_abbr,
                        "opponent_abbreviation": opp_abbr,
                        "is_home": is_home,
                        "position": str(p.get("position") or ""),
                        "goals": _int(p.get("goals")),
                        "assists": _int(p.get("assists")),
                        "points": _int(p.get("points")),
                        "plus_minus": _int(p.get("plusMinus")),
                        "penalty_minutes": _int(p.get("pim")),
                        "power_play_goals": _int(p.get("powerPlayGoals")),
                        "shorthanded_goals": 0,
                        "game_winning_goals": 0,
                        "shots": _int(p.get("sog")),
                        "toi_seconds": _parse_toi_seconds(p.get("toi")),
                        "shifts": _int(p.get("shifts")),
                        "faceoff_win_pct": _pct_100(p.get("faceoffWinningPctg")),
                        "hits": _int(p.get("hits")),
                        "blocked_shots": _int(p.get("blockedShots")),
                    }

            for gl in team_stats.get("goalies") or []:
                pid = _int(gl.get("playerId"))
                if pid <= 0:
                    continue
                toi_seconds = _parse_toi_seconds(gl.get("toi"))
                shots_against = _int(gl.get("shotsAgainst"))
                saves = _int(gl.get("saves"))
                goals_against = _int(gl.get("goalsAgainst"))
                if toi_seconds == 0 and shots_against == 0:
                    continue

                raw_dec = str(gl.get("decision") or "").upper()
                decision = "OTL" if raw_dec == "O" else raw_dec
                save_pct = _float_or_none(gl.get("savePctg"))
                if save_pct is None and shots_against > 0:
                    save_pct = round(saves / shots_against, 4)

                merged_goalies[(gid, pid)] = {
                    "game_id": gid,
                    "game_date": game_date,
                    "player_id": pid,
                    "player_name": _localized(gl.get("name")),
                    "team_abbreviation": team_abbr,
                    "opponent_abbreviation": opp_abbr,
                    "is_home": is_home,
                    "decision": decision,
                    "shots_against": shots_against,
                    "saves": saves,
                    "goals_against": goals_against,
                    "save_pct": save_pct,
                    "shutout": goals_against == 0 and shots_against > 0 and toi_seconds >= 3500,
                    "toi_seconds": toi_seconds,
                }

    skaters_list = sorted(
        merged_skaters.values(),
        key=lambda r: (r["game_date"], r["game_id"], r["points"], r["goals"]),
        reverse=True,
    )
    sk_digest, sk_size = write_json_atomic(
        skaters_path,
        {"season": config.season, "logs": skaters_list},
    )
    manifest.record_file("nhl_skater_game_logs", skaters_path, len(skaters_list), sk_digest, sk_size)
    logger.info("Wrote %d NHL skater game logs to %s", len(skaters_list), skaters_path)

    goalies_list = sorted(
        merged_goalies.values(),
        key=lambda r: (r["game_date"], r["game_id"], r["saves"]),
        reverse=True,
    )
    gl_digest, gl_size = write_json_atomic(
        goalies_path,
        {"season": config.season, "logs": goalies_list},
    )
    manifest.record_file("nhl_goalie_game_logs", goalies_path, len(goalies_list), gl_digest, gl_size)
    logger.info("Wrote %d NHL goalie game logs to %s", len(goalies_list), goalies_path)

    return skaters_list, goalies_list
