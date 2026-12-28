"""Fetch the full NBA season schedule (including upcoming & completed games) via ESPN public API."""

from __future__ import annotations

from datetime import datetime, timedelta, timezone
import logging
from typing import Any
from zoneinfo import ZoneInfo, ZoneInfoNotFoundError

from ..config import ScraperConfig
from ..errors import ScraperFatalError
from ..http_client import RateLimitedRequester
from ..storage import ExportManifest, write_json_atomic
from .espn_client import (
    ESPN_NBA_BASE,
    canonical_team_id,
    espn_get_json,
    espn_season_type_id,
    fetch_espn_team_directory,
    normalize_espn_abbr,
    season_to_espn_year,
)

logger = logging.getLogger(__name__)


try:
    _NBA_ET_TZ: timezone | ZoneInfo = ZoneInfo("America/New_York")
except ZoneInfoNotFoundError:
    _NBA_ET_TZ = timezone(timedelta(hours=-5))


def _utc_to_nba_eastern_date(utc_str: str) -> str:
    """Convert an ISO-8601 UTC timestamp to the official NBA US/Eastern calendar date (YYYY-MM-DD)."""
    text = (utc_str or "").strip()
    if not text:
        return ""
    try:
        iso = text[:-1] + "+00:00" if text.endswith("Z") else text
        dt = datetime.fromisoformat(iso)
        if dt.tzinfo is None:
            dt = dt.replace(tzinfo=timezone.utc)
        return dt.astimezone(_NBA_ET_TZ).strftime("%Y-%m-%d")
    except ValueError:
        return text[:10] if len(text) >= 10 else ""


def _int_or_none(value: Any) -> int | None:
    if value is None or value == "":
        return None
    if isinstance(value, dict):
        value = value.get("value") or value.get("displayValue")
    try:
        return int(float(value))
    except (ValueError, TypeError):
        return None


def _status_code(status_type: dict[str, Any]) -> int:
    state = str(status_type.get("state") or "").lower()
    if state == "post" or status_type.get("completed"):
        return 3
    if state == "in":
        return 2
    return 1


def fetch_schedule(
    config: ScraperConfig,
    requester: RateLimitedRequester,
    manifest: ExportManifest,
) -> list[dict[str, Any]]:
    """Export full season schedule to `schedule.json` and completed-game index for downstream jobs."""
    espn_year = season_to_espn_year(config.season)
    target_season_type = espn_season_type_id(config.season_type)
    wanted = {abbr.upper() for abbr in config.teams}

    logger.info(
        "Fetching full NBA schedule via ESPN for %s (espn_season=%d, type=%d)...",
        config.season,
        espn_year,
        target_season_type,
    )
    directory = fetch_espn_team_directory(config, requester)

    schedule_by_id: dict[str, dict[str, Any]] = {}
    games_index_by_id: dict[str, dict[str, Any]] = {}

    for team_entry in directory:
        abbr = team_entry["abbreviation"]
        if wanted and abbr not in wanted:
            continue
        espn_tid = team_entry["espn_id"]
        url = f"{ESPN_NBA_BASE}/teams/{espn_tid}/schedule?season={espn_year}&seasontype={target_season_type}"
        try:
            payload = espn_get_json(
                url,
                config.timeout_seconds,
                requester,
                f"ESPN.NBA.Schedule({abbr})",
                proxy=config.nba_proxy,
            )
        except ScraperFatalError:
            raise
        except Exception as exc:
            logger.warning("Failed to fetch ESPN schedule for %s: %s", abbr, exc)
            continue

        for event in payload.get("events") or []:
            game_id = str(event.get("id") or "").strip()
            if not game_id:
                continue
            comps = event.get("competitions") or []
            if not comps:
                continue
            comp = comps[0]
            competitors = comp.get("competitors") or []
            home = next((c for c in competitors if c.get("homeAway") == "home"), None)
            away = next((c for c in competitors if c.get("homeAway") == "away"), None)
            if not home or not away:
                continue

            home_abbr = normalize_espn_abbr((home.get("team") or {}).get("abbreviation"))
            away_abbr = normalize_espn_abbr((away.get("team") or {}).get("abbreviation"))
            home_id = canonical_team_id(home_abbr)
            away_id = canonical_team_id(away_abbr)
            if not home_id or not away_id:
                continue

            if wanted and home_abbr not in wanted and away_abbr not in wanted:
                continue

            utc_str = str(comp.get("date") or event.get("date") or "").strip()
            game_date = _utc_to_nba_eastern_date(utc_str)
            status_type = (comp.get("status") or {}).get("type") or {}
            status = _status_code(status_type)
            status_text = str(status_type.get("shortDetail") or status_type.get("description") or "")

            venue = comp.get("venue") or {}
            arena_name = str(venue.get("fullName") or "").strip() or None
            arena_city = str((venue.get("address") or {}).get("city") or "").strip() or None

            broadcaster = None
            broadcasts = comp.get("broadcasts") or []
            if broadcasts:
                names = broadcasts[0].get("names") or broadcasts[0].get("media", {})
                if isinstance(names, list) and names:
                    broadcaster = str(names[0]).strip() or None
                elif isinstance(names, dict) and names.get("shortName"):
                    broadcaster = str(names["shortName"]).strip() or None

            schedule_by_id[game_id] = {
                "game_id": game_id,
                "game_date": game_date,
                "game_time_utc": utc_str or None,
                "game_status": status,
                "status_text": status_text,
                "home_team_id": home_id,
                "home_team_abbreviation": home_abbr,
                "away_team_id": away_id,
                "away_team_abbreviation": away_abbr,
                "arena_name": arena_name,
                "arena_city": arena_city,
                "broadcaster": broadcaster,
            }

            if status == 3:
                games_index_by_id[game_id] = {
                    "game_id": game_id,
                    "game_date": game_date,
                    "home_team_id": home_id,
                    "home_team_abbreviation": home_abbr,
                    "home_score": _int_or_none(home.get("score")),
                    "away_team_id": away_id,
                    "away_team_abbreviation": away_abbr,
                    "away_score": _int_or_none(away.get("score")),
                }

    games = sorted(
        schedule_by_id.values(),
        key=lambda r: (r["game_time_utc"] or r["game_date"], r["game_id"]),
    )
    if not games:
        raise ScraperFatalError(
            "EMPTY_DATASET",
            "ESPN schedule scrape returned 0 games; preserving existing schedule.json.",
        )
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

    completed_index = sorted(
        games_index_by_id.values(),
        key=lambda g: (g["game_date"], g["game_id"]),
        reverse=True,
    )
    write_json_atomic(config.output_dir / ".espn_games_index.json", completed_index)
    return games
