"""Fetch NBA completed games and Play-by-Play logs with clutch tagging via ESPN public API."""

from __future__ import annotations

import logging
from typing import Any

from ..config import ScraperConfig
from ..errors import ScraperFatalError
from ..http_client import RateLimitedRequester
from ..storage import ExportManifest, SyncState, write_json_atomic
from .espn_client import (
    canonical_team_id,
    espn_coord_to_nba_loc,
    format_iso_clock,
    get_or_fetch_game_summary,
    load_cached_schedule_games,
    normalize_espn_abbr,
)
from .schedule import fetch_schedule

logger = logging.getLogger(__name__)

PBP_FORMAT_VERSION = "espn_v2"


def _normalize_espn_action_type(
    raw_play_type: str,
    description: str,
    is_fg: bool,
    is_free_throw: bool,
    score_value: Any,
) -> tuple[str, str | None]:
    """Map ESPN granular play types to canonical NBA action_type + sub_type."""
    cleaned_type = " ".join((raw_play_type or "").split())
    type_low = cleaned_type.lower()
    desc_low = (description or "").lower()

    if is_fg:
        is_three = score_value == 3 or "three point" in desc_low or "3-pt" in desc_low or "3pt" in desc_low
        return ("3pt" if is_three else "2pt"), (cleaned_type or None)
    if is_free_throw:
        return "Free Throw", (cleaned_type or None)
    if "substitution" in type_low or "enters the game for" in desc_low:
        return "Substitution", (cleaned_type or None)
    if "turnover" in type_low or "turnover" in desc_low or "traveling" in type_low or "bad pass" in type_low:
        return "Turnover", (cleaned_type or None)
    if "rebound" in type_low or "rebound" in desc_low:
        return "Rebound", (cleaned_type or None)
    if "foul" in type_low:
        return "Foul", (cleaned_type or None)
    if "challenge" in type_low or "review" in type_low:
        return "Instant Replay", (cleaned_type or None)
    if "timeout" in type_low or "timeout" in desc_low:
        return "Timeout", (cleaned_type or None)
    if "end period" in type_low or "end game" in type_low or "end of " in desc_low:
        return "period", "end"
    if "jumpball" in type_low or "jump ball" in type_low:
        return "Jump Ball", (cleaned_type or None)
    if "violation" in type_low or "goaltending" in type_low or "kicked ball" in type_low or "delay of game" in type_low:
        return "Violation", (cleaned_type or None)
    return cleaned_type, (cleaned_type or None)


def _pbp_file_has_current_format(path: Any) -> bool:
    try:
        with open(path, "r", encoding="utf-8") as fh:
            head = fh.read(512)
        return f'"pbp_format": "{PBP_FORMAT_VERSION}"' in head
    except OSError:
        return False


def _int_or_none(value: Any) -> int | None:
    if value is None or value == "":
        return None
    try:
        return int(value)
    except (TypeError, ValueError):
        return None


def _build_team_id_map(summary: dict[str, Any]) -> dict[str, tuple[int, str]]:
    """Map ESPN team id -> (canonical NBA team_id, canonical 3-letter abbr)."""
    mapping: dict[str, tuple[int, str]] = {}
    for comp in (summary.get("header") or {}).get("competitions") or []:
        for c in comp.get("competitors") or []:
            team = c.get("team") or {}
            espn_id = str(team.get("id") or "").strip()
            abbr = normalize_espn_abbr(team.get("abbreviation"))
            nba_id = canonical_team_id(abbr)
            if espn_id and nba_id:
                mapping[espn_id] = (nba_id, abbr)
    for t in (summary.get("boxscore") or {}).get("teams") or []:
        team = t.get("team") or {}
        espn_id = str(team.get("id") or "").strip()
        abbr = normalize_espn_abbr(team.get("abbreviation"))
        nba_id = canonical_team_id(abbr)
        if espn_id and nba_id and espn_id not in mapping:
            mapping[espn_id] = (nba_id, abbr)
    return mapping


def _build_athlete_name_map(summary: dict[str, Any]) -> dict[int, str]:
    """Map ESPN athlete id -> display name from game boxscore."""
    names: dict[int, str] = {}
    for team_blk in (summary.get("boxscore") or {}).get("players") or []:
        for stat_grp in team_blk.get("statistics") or []:
            for entry in stat_grp.get("athletes") or []:
                ath = entry.get("athlete") or {}
                aid = _int_or_none(ath.get("id"))
                name = str(ath.get("shortName") or ath.get("displayName") or "").strip()
                if aid and name:
                    names[aid] = name
    return names


def normalize_espn_pbp_events(summary: dict[str, Any]) -> list[dict[str, Any]]:
    """Normalize ESPN `/summary` plays into the canonical Chalkboard PBP schema."""
    team_map = _build_team_id_map(summary)
    athlete_names = _build_athlete_name_map(summary)
    raw_plays = summary.get("plays") or []

    normalized: list[dict[str, Any]] = []
    last_home = 0
    last_away = 0

    for idx, play in enumerate(raw_plays, start=1):
        period = int((play.get("period") or {}).get("number") or 0)
        display_clock = (play.get("clock") or {}).get("displayValue")
        clock_iso, seconds_remaining = format_iso_clock(display_clock)

        score_home = _int_or_none(play.get("homeScore"))
        score_away = _int_or_none(play.get("awayScore"))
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

        espn_tid = str((play.get("team") or {}).get("id") or "").strip()
        nba_tid, abbr = team_map.get(espn_tid, (None, None))

        player_id: int | None = None
        participants = play.get("participants") or []
        if participants:
            player_id = _int_or_none((participants[0].get("athlete") or {}).get("id"))
        player_name = athlete_names.get(player_id) if player_id else None

        play_type = str((play.get("type") or {}).get("text") or "").strip()
        description = str(play.get("text") or "").strip()
        is_free_throw = "free throw" in play_type.lower() or "free throw" in description.lower()
        is_fg = bool(play.get("shootingPlay")) and not is_free_throw

        shot_result: str | None = None
        if is_fg or is_free_throw:
            shot_result = "Made" if play.get("scoringPlay") else "Missed"

        loc = espn_coord_to_nba_loc(play.get("coordinate")) if is_fg else None
        x_legacy = loc[0] if loc else None
        y_legacy = loc[1] if loc else None

        action_type, sub_type = _normalize_espn_action_type(
            play_type, description, is_fg, is_free_throw, play.get("scoreValue")
        )

        normalized.append(
            {
                "action_number": idx,
                "period": period,
                "clock": clock_iso,
                "seconds_remaining": seconds_remaining,
                "team_id": nba_tid,
                "team_abbreviation": abbr,
                "player_id": player_id,
                "player_name": player_name,
                "action_type": action_type,
                "sub_type": sub_type,
                "description": description,
                "score_home": last_home,
                "score_away": last_away,
                "score_margin": margin,
                "is_field_goal": is_fg,
                "shot_result": shot_result,
                "x_legacy": x_legacy,
                "y_legacy": y_legacy,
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
    """Export `games.json` and incremental `pbp/<GAME_ID>.json` logs via ESPN."""
    games = load_cached_schedule_games(config)
    if not games:
        fetch_schedule(config, requester, manifest)
        games = load_cached_schedule_games(config)

    if not games:
        raise ScraperFatalError(
            "EMPTY_DATASET",
            "No completed NBA games available; preserving existing games.json.",
        )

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
    logger.info("Wrote %d completed NBA games to %s", len(games), games_path)

    pbp_targets = games[: config.max_games] if config.max_games >= 0 else games
    fetched_count = 0

    for game in pbp_targets:
        game_id = game["game_id"]
        pbp_path = config.output_dir / "pbp" / f"{game_id}.json"

        if game_id in sync_state.synced_pbp_game_ids and pbp_path.exists() and _pbp_file_has_current_format(pbp_path):
            logger.debug("Skipping already-synced PBP for game %s", game_id)
            continue

        logger.info(
            "Fetching ESPN summary/PBP for game %s (%s @ %s on %s)...",
            game_id,
            game["away_team_abbreviation"],
            game["home_team_abbreviation"],
            game["game_date"],
        )
        summary = get_or_fetch_game_summary(game_id, config, requester, is_final=True)
        if summary is None:
            continue

        events = normalize_espn_pbp_events(summary)
        clutch_count = sum(1 for e in events if e["is_clutch"])

        digest, size = write_json_atomic(
            pbp_path,
            {
                "pbp_format": PBP_FORMAT_VERSION,
                "game_id": game_id,
                "game_date": game["game_date"],
                "home_team_abbreviation": game["home_team_abbreviation"],
                "away_team_abbreviation": game["away_team_abbreviation"],
                "season": config.season,
                "season_type": config.season_type,
                "clutch_event_count": clutch_count,
                "events": events,
            },
        )
        manifest.record_file("pbp", pbp_path, len(events), digest, size)
        sync_state.synced_pbp_game_ids.add(game_id)
        fetched_count += 1
        logger.info(
            "Wrote %d PBP events (%d clutch) for game %s to %s",
            len(events),
            clutch_count,
            game_id,
            pbp_path,
        )

    return games, fetched_count
