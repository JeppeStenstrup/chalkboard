"""Fetch the full NBA season schedule (including upcoming games) via ScheduleLeagueV2."""

from __future__ import annotations

import logging
from typing import Any

from nba_api.stats.endpoints import ScheduleLeagueV2

from ..config import ScraperConfig
from ..http_client import RateLimitedRequester
from ..storage import ExportManifest, write_json_atomic

logger = logging.getLogger(__name__)


def _int_or_none(value: Any) -> int | None:
    if value is None or value == "":
        return None
    try:
        return int(float(value))
    except (ValueError, TypeError):
        return None


def _str_or_none(value: Any) -> str | None:
    if value is None:
        return None
    text = str(value).strip()
    return text if text else None


def normalize_schedule(raw_rows: list[dict[str, Any]], team_filter: tuple[str, ...]) -> list[dict[str, Any]]:
    """Normalize ScheduleLeagueV2 SeasonGames rows into schedule records."""
    wanted = {abbr.upper() for abbr in team_filter}
    normalized: list[dict[str, Any]] = []

    for row in raw_rows:
        game_id = str(row.get("gameId") or "").strip()
        home_abbr = str(row.get("homeTeam_teamTricode") or "").strip().upper()
        away_abbr = str(row.get("awayTeam_teamTricode") or "").strip().upper()
        if not game_id or not home_abbr or not away_abbr:
            continue

        if wanted and home_abbr not in wanted and away_abbr not in wanted:
            continue

        utc_str = str(row.get("gameDateTimeUTC") or "").strip()
        game_date = utc_str[:10] if len(utc_str) >= 10 else str(row.get("gameDate") or "")[:10]

        normalized.append(
            {
                "game_id": game_id,
                "game_date": game_date,
                "game_time_utc": utc_str or None,
                "game_status": int(row.get("gameStatus") or 1),
                "status_text": str(row.get("gameStatusText") or ""),
                "home_team_id": _int_or_none(row.get("homeTeam_teamId")),
                "home_team_abbreviation": home_abbr,
                "away_team_id": _int_or_none(row.get("awayTeam_teamId")),
                "away_team_abbreviation": away_abbr,
                "arena_name": _str_or_none(row.get("arenaName")),
                "arena_city": _str_or_none(row.get("arenaCity")),
                "broadcaster": _str_or_none(row.get("nationalBroadcasters_broadcasterDisplay")),
            }
        )

    return sorted(normalized, key=lambda r: (r["game_time_utc"] or r["game_date"], r["game_id"]))


def fetch_schedule(
    config: ScraperConfig,
    requester: RateLimitedRequester,
    manifest: ExportManifest,
) -> list[dict[str, Any]]:
    """Export full season schedule (including upcoming games) to `schedule.json`."""
    logger.info("Fetching full NBA schedule for %s...", config.season)
    raw_rows = requester.execute(
        f"ScheduleLeagueV2({config.season})",
        lambda: ScheduleLeagueV2(
            league_id="00",
            season=config.season,
            timeout=config.timeout_seconds,
            proxy=config.nba_proxy,
        )
        .get_normalized_dict()
        .get("SeasonGames", []),
    )
    games = normalize_schedule(raw_rows, config.teams)

    out_path = config.output_dir / "schedule.json"
    digest, size = write_json_atomic(
        out_path,
        {
            "season": config.season,
            "games": games,
        },
    )
    manifest.record_file("schedule", out_path, len(games), digest, size)
    logger.info("Wrote %d scheduled games to %s", len(games), out_path)
    return games
