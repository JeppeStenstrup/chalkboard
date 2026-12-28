"""Fetch NBA teams (canonical static metadata) and active rosters via ESPN public API."""

from __future__ import annotations

import logging
from typing import Any

from nba_api.stats.static import teams as nba_static_teams

from ..config import ScraperConfig
from ..errors import ScraperFatalError
from ..http_client import RateLimitedRequester
from ..storage import ExportManifest, write_json_atomic
from .espn_client import ESPN_NBA_BASE, espn_get_json, fetch_espn_team_directory

logger = logging.getLogger(__name__)


def normalize_teams(raw_teams: list[dict[str, Any]]) -> list[dict[str, Any]]:
    normalized = [
        {
            "team_id": int(t["id"]),
            "abbreviation": str(t["abbreviation"]),
            "full_name": str(t["full_name"]),
            "nickname": str(t["nickname"]),
            "city": str(t["city"]),
            "state": str(t.get("state") or ""),
            "year_founded": int(t["year_founded"]) if t.get("year_founded") else None,
        }
        for t in raw_teams
    ]
    return sorted(normalized, key=lambda t: t["abbreviation"])


def _extract_bio(athlete: dict[str, Any]) -> dict[str, Any]:
    college = athlete.get("college")
    college_name = college.get("name") if isinstance(college, dict) else None
    birth = athlete.get("birthPlace")
    country = birth.get("country") if isinstance(birth, dict) else None
    draft = athlete.get("draft")
    draft_year = str(draft.get("year")) if isinstance(draft, dict) and draft.get("year") else None
    draft_round = str(draft.get("round")) if isinstance(draft, dict) and draft.get("round") else None
    draft_num = str(draft.get("selection")) if isinstance(draft, dict) and draft.get("selection") else None
    weight_raw = str(athlete.get("displayWeight") or "").replace(" lbs", "").strip() or None
    return {
        "age": float(athlete["age"]) if athlete.get("age") is not None else None,
        "height": str(athlete.get("displayHeight") or "").strip() or None,
        "weight": weight_raw,
        "college": str(college_name).strip() if college_name else None,
        "country": str(country).strip() if country else None,
        "draft_year": draft_year,
        "draft_round": draft_round,
        "draft_number": draft_num,
    }


def fetch_teams_and_players(
    config: ScraperConfig,
    requester: RateLimitedRequester,
    manifest: ExportManifest,
) -> tuple[list[dict[str, Any]], list[dict[str, Any]]]:
    """Export `teams.json`, `players.json`, and cached ESPN player bio metadata."""
    logger.info("Exporting canonical NBA teams...")
    raw_teams = nba_static_teams.get_teams()
    teams = normalize_teams(raw_teams)

    teams_path = config.output_dir / "teams.json"
    digest, size = write_json_atomic(
        teams_path,
        {"season": config.season, "teams": teams},
    )
    manifest.record_file("teams", teams_path, len(teams), digest, size)
    logger.info("Wrote %d teams to %s", len(teams), teams_path)

    logger.info("Fetching active NBA rosters via ESPN for season %s...", config.season)
    directory = fetch_espn_team_directory(config, requester)
    wanted = {t.upper() for t in config.teams}

    players_by_id: dict[int, dict[str, Any]] = {}
    bio_by_id: dict[str, dict[str, Any]] = {}

    for team_entry in directory:
        abbr = team_entry["abbreviation"]
        if wanted and abbr not in wanted:
            continue
        espn_tid = team_entry["espn_id"]
        nba_tid = team_entry["nba_team_id"]
        try:
            payload = espn_get_json(
                f"{ESPN_NBA_BASE}/teams/{espn_tid}/roster",
                config.timeout_seconds,
                requester,
                f"ESPN.NBA.Roster({abbr})",
                proxy=config.nba_proxy,
            )
        except ScraperFatalError:
            raise
        except Exception as exc:
            logger.warning("Failed to fetch ESPN roster for %s: %s", abbr, exc)
            continue

        for athlete in payload.get("athletes") or []:
            try:
                pid = int(athlete.get("id") or 0)
            except (TypeError, ValueError):
                continue
            if pid <= 0:
                continue

            full_name = str(athlete.get("fullName") or athlete.get("displayName") or "").strip()
            if not full_name:
                continue

            exp = athlete.get("experience")
            exp_years = int(exp.get("years") or 0) if isinstance(exp, dict) else 0
            players_by_id[pid] = {
                "player_id": pid,
                "full_name": full_name,
                "team_id": nba_tid,
                "team_abbreviation": abbr,
                "is_active": True,
                "from_year": str(2026 - exp_years) if exp_years >= 0 else None,
                "to_year": None,
            }
            bio_by_id[str(pid)] = _extract_bio(athlete)

    players = sorted(players_by_id.values(), key=lambda p: p["player_id"])
    if not players:
        raise ScraperFatalError(
            "EMPTY_DATASET",
            "ESPN roster scrape returned 0 players; preserving existing players.json.",
        )
    players_path = config.output_dir / "players.json"
    digest, size = write_json_atomic(
        players_path,
        {"season": config.season, "players": players},
    )
    manifest.record_file("players", players_path, len(players), digest, size)
    logger.info("Wrote %d players to %s", len(players), players_path)

    write_json_atomic(config.output_dir / ".espn_player_bio.json", bio_by_id)
    return teams, players
