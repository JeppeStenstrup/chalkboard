"""Fetch NBA teams and active players for a season."""

from __future__ import annotations

import logging
from typing import Any

from nba_api.stats.endpoints import CommonAllPlayers
from nba_api.stats.static import teams as nba_static_teams

from ..config import ScraperConfig
from ..http_client import RateLimitedRequester
from ..storage import ExportManifest, write_json_atomic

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
            "logo_url": f"https://cdn.nba.com/logos/nba/{int(t['id'])}/primary/L/logo.svg",
        }
        for t in raw_teams
    ]
    return sorted(normalized, key=lambda t: t["abbreviation"])


def normalize_players(raw_players: list[dict[str, Any]]) -> list[dict[str, Any]]:
    normalized = []
    for p in raw_players:
        team_id = p.get("TEAM_ID")
        normalized.append(
            {
                "player_id": int(p["PERSON_ID"]),
                "full_name": str(p.get("DISPLAY_FIRST_LAST") or ""),
                "team_id": int(team_id) if team_id else None,
                "team_abbreviation": str(p.get("TEAM_ABBREVIATION") or "") or None,
                "is_active": bool(p.get("ROSTERSTATUS", 0)),
                "from_year": str(p.get("FROM_YEAR") or "") or None,
                "to_year": str(p.get("TO_YEAR") or "") or None,
            }
        )
    return sorted(normalized, key=lambda p: p["player_id"])


def fetch_teams_and_players(
    config: ScraperConfig,
    requester: RateLimitedRequester,
    manifest: ExportManifest,
) -> tuple[list[dict[str, Any]], list[dict[str, Any]]]:
    """Export `teams.json` and `players.json`."""
    logger.info("Fetching NBA teams (static list)...")
    raw_teams = nba_static_teams.get_teams()
    teams = normalize_teams(raw_teams)

    teams_path = config.output_dir / "teams.json"
    digest, size = write_json_atomic(
        teams_path,
        {"season": config.season, "teams": teams},
    )
    manifest.record_file("teams", teams_path, len(teams), digest, size)
    logger.info("Wrote %d teams to %s", len(teams), teams_path)

    logger.info("Fetching active NBA players for season %s...", config.season)
    raw_players = requester.execute(
        f"CommonAllPlayers({config.season})",
        lambda: CommonAllPlayers(
            is_only_current_season=1,
            league_id="00",
            season=config.season,
            timeout=config.timeout_seconds,
            proxy=config.nba_proxy,
        ).get_normalized_dict().get("CommonAllPlayers", []),
    )
    players = normalize_players(raw_players)

    players_path = config.output_dir / "players.json"
    digest, size = write_json_atomic(
        players_path,
        {"season": config.season, "players": players},
    )
    manifest.record_file("players", players_path, len(players), digest, size)
    logger.info("Wrote %d players to %s", len(players), players_path)

    return teams, players
