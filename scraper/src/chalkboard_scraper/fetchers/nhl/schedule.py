"""Fetch NHL full-season schedule and completed games via club-schedule-season."""

from __future__ import annotations

import logging
from typing import Any

import requests

from ...config import ScraperConfig
from ...http_client import RateLimitedRequester
from ...storage import ExportManifest, write_json_atomic
from .teams import NHL_HEADERS, NHL_WEB_BASE, _int, _localized, nhl_season_id

logger = logging.getLogger(__name__)


def _game_status_code(game_state: str) -> int:
    state = (game_state or "").upper()
    if state in ("OFF", "FINAL"):
        return 3
    if state in ("LIVE", "CRIT"):
        return 2
    return 1


def fetch_nhl_schedule_and_games(
    config: ScraperConfig,
    requester: RateLimitedRequester,
    manifest: ExportManifest,
    team_abbreviations: list[str],
) -> tuple[list[dict[str, Any]], list[dict[str, Any]]]:
    """Export `schedule.json` (all season games) and `games.json` (completed games)."""
    session = requests.Session()
    session.headers.update(NHL_HEADERS)
    season_id = nhl_season_id(config.season)

    all_games_by_id: dict[str, dict[str, Any]] = {}
    for abbr in team_abbreviations:
        try:
            payload = requester.execute(
                f"NHL.Schedule({abbr}, {season_id})",
                lambda a=abbr: _get_json(
                    session,
                    f"{NHL_WEB_BASE}/club-schedule-season/{a}/{season_id}",
                    config.timeout_seconds,
                ),
            )
        except Exception:
            logger.warning("Failed to fetch schedule for %s; skipping.", abbr)
            continue

        for g in payload.get("games", []) or []:
            # Regular season (2) and playoffs (3)
            game_type = _int(g.get("gameType"))
            if game_type not in (2, 3):
                continue

            gid = str(g.get("id") or "").strip()
            if not gid or gid in all_games_by_id:
                continue

            home = g.get("homeTeam") or {}
            away = g.get("awayTeam") or {}
            home_abbr = str(home.get("abbrev") or "").upper()
            away_abbr = str(away.get("abbrev") or "").upper()
            if not home_abbr or not away_abbr:
                continue

            state = str(g.get("gameState") or "FUT")
            period_type = str((g.get("gameOutcome") or {}).get("lastPeriodType") or "")
            broadcasts = g.get("tvBroadcasts") or []
            broadcaster = str(broadcasts[0].get("network") or "") if broadcasts else None

            all_games_by_id[gid] = {
                "game_id": gid,
                "game_type": game_type,
                "game_date": str(g.get("gameDate") or "")[:10],
                "game_time_utc": str(g.get("startTimeUTC") or "") or None,
                "game_status": _game_status_code(state),
                "status_text": period_type or state,
                "home_team_id": _int(home.get("id")) or None,
                "home_team_abbreviation": home_abbr,
                "home_score": _int(home.get("score")) if home.get("score") is not None else None,
                "away_team_id": _int(away.get("id")) or None,
                "away_team_abbreviation": away_abbr,
                "away_score": _int(away.get("score")) if away.get("score") is not None else None,
                "arena_name": _localized(g.get("venue")) or None,
                "broadcaster": broadcaster or None,
                "last_period_type": period_type or None,
            }

    schedule = sorted(
        all_games_by_id.values(),
        key=lambda r: (r["game_time_utc"] or r["game_date"], r["game_id"]),
    )
    schedule_path = config.output_dir / "schedule.json"
    s_digest, s_size = write_json_atomic(
        schedule_path,
        {"season": config.season, "games": schedule},
    )
    manifest.record_file("schedule", schedule_path, len(schedule), s_digest, s_size)
    logger.info("Wrote %d NHL scheduled games to %s", len(schedule), schedule_path)

    completed = [g for g in schedule if g["game_status"] == 3]
    completed.sort(key=lambda r: (r["game_date"], r["game_id"]), reverse=True)
    games_path = config.output_dir / "games.json"
    g_digest, g_size = write_json_atomic(
        games_path,
        {
            "season": config.season,
            "season_type": config.season_type,
            "games": completed,
        },
    )
    manifest.record_file("games", games_path, len(completed), g_digest, g_size)
    logger.info("Wrote %d completed NHL games to %s", len(completed), games_path)

    return schedule, completed


def _get_json(session: requests.Session, url: str, timeout: int) -> dict[str, Any]:
    resp = session.get(url, timeout=timeout)
    resp.raise_for_status()
    return resp.json()
