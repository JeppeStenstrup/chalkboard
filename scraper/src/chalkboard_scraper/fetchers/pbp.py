"""Fetch recent NBA games and PlayByPlayV3 logs with clutch tagging."""

from __future__ import annotations

import logging
import re
from typing import Any

from nba_api.stats.endpoints import LeagueGameFinder, PlayByPlayV3

from ..config import ScraperConfig
from ..http_client import RateLimitedRequester
from ..storage import ExportManifest, SyncState, write_json_atomic

logger = logging.getLogger(__name__)

_ISO_CLOCK_RE = re.compile(r"^PT(?:(\d+)M)?(?:(\d+(?:\.\d+)?)S)?$")


def parse_pbp_clock_seconds(clock: str | None) -> float | None:
    """Parse an NBA PlayByPlayV3 ISO-8601 clock like 'PT04M32.00S' into seconds remaining."""
    if not clock:
        return None
    match = _ISO_CLOCK_RE.match(clock.strip())
    if not match:
        return None
    minutes = int(match.group(1) or 0)
    seconds = float(match.group(2) or 0.0)
    return minutes * 60.0 + seconds


def _int_or_none(value: Any) -> int | None:
    if value is None or value == "":
        return None
    try:
        return int(value)
    except (TypeError, ValueError):
        return None


def normalize_games(raw_rows: list[dict[str, Any]], team_filter: tuple[str, ...]) -> list[dict[str, Any]]:
    """Collapse two-row-per-game LeagueGameFinder output into one record per game."""
    wanted = {abbr.upper() for abbr in team_filter}
    grouped: dict[str, dict[str, Any]] = {}

    for row in raw_rows:
        game_id = str(row["GAME_ID"])
        matchup = str(row.get("MATCHUP") or "")
        abbr = str(row.get("TEAM_ABBREVIATION") or "")
        team_id = int(row["TEAM_ID"])
        pts = _int_or_none(row.get("PTS"))

        game = grouped.setdefault(
            game_id,
            {
                "game_id": game_id,
                "game_date": str(row.get("GAME_DATE") or ""),
                "home_team_id": None,
                "home_team_abbreviation": None,
                "home_score": None,
                "away_team_id": None,
                "away_team_abbreviation": None,
                "away_score": None,
            },
        )
        # In NBA MATCHUP strings: "DEN vs. BOS" means DEN is home; "BOS @ DEN" means BOS is away.
        if "vs." in matchup:
            game["home_team_id"] = team_id
            game["home_team_abbreviation"] = abbr
            game["home_score"] = pts
        else:
            game["away_team_id"] = team_id
            game["away_team_abbreviation"] = abbr
            game["away_score"] = pts

    games = list(grouped.values())
    if wanted:
        games = [
            g
            for g in games
            if (g["home_team_abbreviation"] or "").upper() in wanted
            or (g["away_team_abbreviation"] or "").upper() in wanted
        ]

    # Sort newest games first.
    games.sort(key=lambda g: (g["game_date"], g["game_id"]), reverse=True)
    return games


def normalize_pbp_events(raw_events: list[dict[str, Any]]) -> list[dict[str, Any]]:
    """Normalize PlayByPlayV3 events and annotate clutch-time possessions."""
    normalized: list[dict[str, Any]] = []
    last_home = 0
    last_away = 0

    for row in raw_events:
        period = int(row.get("period") or 0)
        clock = str(row.get("clock") or "")
        seconds_remaining = parse_pbp_clock_seconds(clock)

        score_home = _int_or_none(row.get("scoreHome"))
        score_away = _int_or_none(row.get("scoreAway"))
        if score_home is not None:
            last_home = score_home
        if score_away is not None:
            last_away = score_away

        margin = abs(last_home - last_away)
        is_clutch = (
            period >= 4
            and seconds_remaining is not None
            and seconds_remaining <= 300.0
            and margin <= 5
        )

        normalized.append(
            {
                "action_number": int(row.get("actionNumber") or 0),
                "period": period,
                "clock": clock,
                "seconds_remaining": seconds_remaining,
                "team_id": _int_or_none(row.get("teamId")),
                "team_abbreviation": str(row.get("teamTricode") or "") or None,
                "player_id": _int_or_none(row.get("personId")),
                "player_name": str(row.get("playerNameI") or row.get("playerName") or "") or None,
                "action_type": str(row.get("actionType") or ""),
                "sub_type": str(row.get("subType") or "") or None,
                "description": str(row.get("description") or ""),
                "score_home": last_home,
                "score_away": last_away,
                "score_margin": margin,
                "is_field_goal": bool(row.get("isFieldGoal", 0)),
                "shot_result": str(row.get("shotResult") or "") or None,
                "x_legacy": _int_or_none(row.get("xLegacy")),
                "y_legacy": _int_or_none(row.get("yLegacy")),
                "is_clutch": is_clutch,
            }
        )

    return normalized


def fetch_games_and_pbp(
    config: ScraperConfig,
    requester: RateLimitedRequester,
    manifest: ExportManifest,
    sync_state: SyncState,
) -> tuple[list[dict[str, Any]], int]:
    """Export `games.json` and incremental `pbp/<GAME_ID>.json` logs."""
    logger.info("Fetching recent NBA games for %s (%s)...", config.season, config.season_type)
    raw_games = requester.execute(
        f"LeagueGameFinder({config.season})",
        lambda: LeagueGameFinder(
            league_id_nullable="00",
            season_nullable=config.season,
            season_type_nullable=config.season_type,
            timeout=config.timeout_seconds,
            proxy=config.nba_proxy,
        ).get_normalized_dict().get("LeagueGameFinderResults", []),
    )
    games = normalize_games(raw_games, config.teams)

    games_path = config.output_dir / "games.json"
    digest, size = write_json_atomic(
        games_path,
        {
            "season": config.season,
            "season_type": config.season_type,
            "games": games,
        },
    )
    manifest.record_file("games", games_path, len(games), digest, size)
    logger.info("Wrote %d games to %s", len(games), games_path)

    pbp_targets = games[: config.max_games] if config.max_games >= 0 else games
    fetched_count = 0
    for game in pbp_targets:
        game_id = game["game_id"]
        pbp_path = config.output_dir / "pbp" / f"{game_id}.json"

        if game_id in sync_state.synced_pbp_game_ids and pbp_path.exists():
            logger.debug("Skipping already-synced PBP for game %s", game_id)
            continue

        logger.info(
            "Fetching PlayByPlayV3 for game %s (%s @ %s on %s)...",
            game_id,
            game["away_team_abbreviation"],
            game["home_team_abbreviation"],
            game["game_date"],
        )
        raw_events = requester.execute(
            f"PlayByPlayV3({game_id})",
            lambda gid=game_id: PlayByPlayV3(
                game_id=gid,
                timeout=config.timeout_seconds,
            proxy=config.nba_proxy,
            ).get_normalized_dict().get("PlayByPlay", []),
        )
        events = normalize_pbp_events(raw_events)
        digest, size = write_json_atomic(
            pbp_path,
            {
                "game_id": game_id,
                "game_date": game["game_date"],
                "home_team_abbreviation": game["home_team_abbreviation"],
                "away_team_abbreviation": game["away_team_abbreviation"],
                "events": events,
            },
        )
        manifest.record_file("pbp", pbp_path, len(events), digest, size)
        sync_state.synced_pbp_game_ids.add(game_id)
        fetched_count += 1
        logger.info("Wrote %d PBP events for game %s", len(events), game_id)

    return games, fetched_count
