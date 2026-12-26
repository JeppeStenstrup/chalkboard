"""Fetch Synergy offensive play-type frequencies and efficiency stats."""

from __future__ import annotations

import logging
from typing import Any

from nba_api.stats.endpoints import SynergyPlayTypes

from ..config import ScraperConfig
from ..http_client import RateLimitedRequester
from ..storage import ExportManifest, write_json_atomic

logger = logging.getLogger(__name__)

# Core offensive play types that map cleanly to Chalkboard's playbook concepts.
OFFENSIVE_PLAY_TYPES: tuple[str, ...] = (
    "PRBallHandler",
    "PRRollman",
    "Handoff",
    "OffScreen",
    "Spotup",
    "Cut",
    "Postup",
    "Isolation",
    "Transition",
)


def _float_or_none(value: Any) -> float | None:
    if value is None or value == "":
        return None
    return float(value)


def normalize_playtype_rows(
    raw_rows: list[dict[str, Any]],
    entity_type: str,
    play_type: str,
) -> list[dict[str, Any]]:
    normalized = []
    for row in raw_rows:
        item: dict[str, Any] = {
            "entity_type": entity_type,
            "team_id": int(row["TEAM_ID"]) if row.get("TEAM_ID") else None,
            "team_abbreviation": str(row.get("TEAM_ABBREVIATION") or ""),
            "team_name": str(row.get("TEAM_NAME") or ""),
            "play_type": str(row.get("PLAY_TYPE") or play_type),
            "type_grouping": str(row.get("TYPE_GROUPING") or "offensive"),
            "games_played": int(row.get("GP") or 0),
            "possessions_per_game": _float_or_none(row.get("POSS")),
            "frequency_pct": _float_or_none(row.get("POSS_PCT")),
            "points_per_possession": _float_or_none(row.get("PPP")),
            "fg_pct": _float_or_none(row.get("FG_PCT")),
            "efg_pct": _float_or_none(row.get("EFG_PCT")),
            "points_per_game": _float_or_none(row.get("PTS")),
            "percentile": _float_or_none(row.get("PERCENTILE")),
        }
        if entity_type == "player":
            item["player_id"] = int(row["PLAYER_ID"]) if row.get("PLAYER_ID") else None
            item["player_name"] = str(row.get("PLAYER_NAME") or "")
        normalized.append(item)
    return normalized


def fetch_playtypes(
    config: ScraperConfig,
    requester: RateLimitedRequester,
    manifest: ExportManifest,
) -> list[dict[str, Any]]:
    """Export offensive Synergy play-type stats to `play_types.json`."""
    all_rows: list[dict[str, Any]] = []
    wanted_teams = {abbr.upper() for abbr in config.teams}

    entity_modes: list[tuple[str, str]] = [("team", "T")]
    if config.include_player_playtypes:
        entity_modes.append(("player", "P"))

    for entity_type, mode_code in entity_modes:
        for play_type in OFFENSIVE_PLAY_TYPES:
            logger.info(
                "Fetching Synergy play-type '%s' (%s, %s)...",
                play_type,
                entity_type,
                config.season,
            )
            raw_rows = requester.execute(
                f"SynergyPlayTypes({play_type}, {entity_type}, {config.season})",
                lambda pt=play_type, mc=mode_code: SynergyPlayTypes(
                    league_id="00",
                    per_mode_simple="PerGame",
                    player_or_team_abbreviation=mc,
                    season_type_all_star=config.season_type,
                    season=config.season,
                    play_type_nullable=pt,
                    type_grouping_nullable="offensive",
                    timeout=config.timeout_seconds,
                    proxy=config.nba_proxy,
                ).get_normalized_dict().get("SynergyPlayType", []),
            )
            rows = normalize_playtype_rows(raw_rows, entity_type=entity_type, play_type=play_type)
            if wanted_teams:
                rows = [r for r in rows if r["team_abbreviation"].upper() in wanted_teams]
            all_rows.extend(rows)

    out_path = config.output_dir / "play_types.json"
    digest, size = write_json_atomic(
        out_path,
        {
            "season": config.season,
            "season_type": config.season_type,
            "play_types": all_rows,
        },
    )
    manifest.record_file("play_types", out_path, len(all_rows), digest, size)
    logger.info("Wrote %d play-type rows to %s", len(all_rows), out_path)
    return all_rows
