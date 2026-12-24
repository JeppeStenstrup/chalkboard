"""Fetch NHL skater and goalie season stats via api-web.nhle.com/v1/club-stats."""

from __future__ import annotations

import logging
from typing import Any

import requests

from ...config import ScraperConfig
from ...http_client import RateLimitedRequester
from ...storage import ExportManifest, write_json_atomic
from .teams import NHL_HEADERS, NHL_WEB_BASE, _float_or_none, _int, _localized, nhl_season_id

logger = logging.getLogger(__name__)


def fetch_nhl_player_stats(
    config: ScraperConfig,
    requester: RateLimitedRequester,
    manifest: ExportManifest,
    team_abbreviations: list[str],
) -> tuple[list[dict[str, Any]], list[dict[str, Any]]]:
    """Export `skater_season_stats.json` and `goalie_season_stats.json`."""
    session = requests.Session()
    session.headers.update(NHL_HEADERS)
    season_id = nhl_season_id(config.season)

    skaters_by_id: dict[int, dict[str, Any]] = {}
    goalies_by_id: dict[int, dict[str, Any]] = {}

    for abbr in team_abbreviations:
        try:
            payload = requester.execute(
                f"NHL.ClubStats({abbr}, {season_id})",
                lambda a=abbr: _get_json(
                    session,
                    f"{NHL_WEB_BASE}/club-stats/{a}/{season_id}/2",
                    config.timeout_seconds,
                ),
            )
        except Exception:
            logger.warning("Failed to fetch club-stats for %s; trying /now fallback.", abbr)
            try:
                payload = requester.execute(
                    f"NHL.ClubStatsNow({abbr})",
                    lambda a=abbr: _get_json(
                        session,
                        f"{NHL_WEB_BASE}/club-stats/{a}/now",
                        config.timeout_seconds,
                    ),
                )
            except Exception:
                continue

        for row in payload.get("skaters", []) or []:
            pid = _int(row.get("playerId"))
            if pid <= 0:
                continue
            name = f"{_localized(row.get('firstName'))} {_localized(row.get('lastName'))}".strip()
            gp = _int(row.get("gamesPlayed"))
            existing = skaters_by_id.get(pid)
            if existing is not None and existing["games_played"] >= gp:
                continue

            skaters_by_id[pid] = {
                "player_id": pid,
                "player_name": name,
                "team_abbreviation": abbr,
                "position": str(row.get("positionCode") or ""),
                "games_played": gp,
                "goals": _int(row.get("goals")),
                "assists": _int(row.get("assists")),
                "points": _int(row.get("points")),
                "plus_minus": _int(row.get("plusMinus")),
                "penalty_minutes": _int(row.get("penaltyMinutes")),
                "power_play_goals": _int(row.get("powerPlayGoals")),
                "shorthanded_goals": _int(row.get("shorthandedGoals")),
                "game_winning_goals": _int(row.get("gameWinningGoals")),
                "overtime_goals": _int(row.get("overtimeGoals")),
                "shots": _int(row.get("shots")),
                "shooting_pct": _float_or_none(row.get("shootingPctg")),
                "avg_toi_seconds": _float_or_none(row.get("avgTimeOnIcePerGame")),
                "avg_shifts_per_game": _float_or_none(row.get("avgShiftsPerGame")),
                "faceoff_win_pct": _float_or_none(row.get("faceoffWinPctg")),
                "headshot_url": str(row.get("headshot") or "") or None,
            }

        for row in payload.get("goalies", []) or []:
            pid = _int(row.get("playerId"))
            if pid <= 0:
                continue
            name = f"{_localized(row.get('firstName'))} {_localized(row.get('lastName'))}".strip()
            gp = _int(row.get("gamesPlayed"))
            existing = goalies_by_id.get(pid)
            if existing is not None and existing["games_played"] >= gp:
                continue

            goalies_by_id[pid] = {
                "player_id": pid,
                "player_name": name,
                "team_abbreviation": abbr,
                "games_played": gp,
                "games_started": _int(row.get("gamesStarted")),
                "wins": _int(row.get("wins")),
                "losses": _int(row.get("losses")),
                "ot_losses": _int(row.get("overtimeLosses")),
                "goals_against_avg": _float_or_none(row.get("goalsAgainstAverage")),
                "save_pct": _float_or_none(row.get("savePercentage")),
                "shots_against": _int(row.get("shotsAgainst")),
                "saves": _int(row.get("saves")),
                "goals_against": _int(row.get("goalsAgainst")),
                "shutouts": _int(row.get("shutouts")),
                "toi_seconds": _int(row.get("timeOnIce")),
                "headshot_url": str(row.get("headshot") or "") or None,
            }

    skaters = sorted(
        skaters_by_id.values(),
        key=lambda r: (-r["points"], -r["goals"], r["player_name"]),
    )
    skaters_path = config.output_dir / "skater_season_stats.json"
    s_digest, s_size = write_json_atomic(
        skaters_path,
        {"season": config.season, "season_type": config.season_type, "skaters": skaters},
    )
    manifest.record_file("skater_season_stats", skaters_path, len(skaters), s_digest, s_size)
    logger.info("Wrote %d NHL skater season stats to %s", len(skaters), skaters_path)

    goalies = sorted(
        goalies_by_id.values(),
        key=lambda r: (-r["wins"], -(r["save_pct"] or 0.0), r["player_name"]),
    )
    goalies_path = config.output_dir / "goalie_season_stats.json"
    g_digest, g_size = write_json_atomic(
        goalies_path,
        {"season": config.season, "season_type": config.season_type, "goalies": goalies},
    )
    manifest.record_file("goalie_season_stats", goalies_path, len(goalies), g_digest, g_size)
    logger.info("Wrote %d NHL goalie season stats to %s", len(goalies), goalies_path)

    return skaters, goalies


def _get_json(session: requests.Session, url: str, timeout: int) -> dict[str, Any]:
    resp = session.get(url, timeout=timeout)
    resp.raise_for_status()
    return resp.json()
