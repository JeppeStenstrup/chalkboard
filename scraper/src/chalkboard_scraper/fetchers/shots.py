"""Fetch NBA shot chart coordinates (ShotChartDetail) per team."""

from __future__ import annotations

import logging
from typing import Any

from nba_api.stats.endpoints import ShotChartDetail
from nba_api.stats.static import teams as nba_static_teams

from ..config import ScraperConfig
from ..http_client import RateLimitedRequester
from ..storage import ExportManifest, write_json_atomic

logger = logging.getLogger(__name__)


def normalize_shots(raw_shots: list[dict[str, Any]]) -> list[dict[str, Any]]:
    normalized = []
    for row in raw_shots:
        normalized.append(
            {
                "game_id": str(row["GAME_ID"]),
                "game_event_id": int(row["GAME_EVENT_ID"]),
                "game_date": str(row.get("GAME_DATE") or ""),
                "player_id": int(row["PLAYER_ID"]),
                "player_name": str(row.get("PLAYER_NAME") or ""),
                "team_id": int(row["TEAM_ID"]),
                "period": int(row.get("PERIOD") or 0),
                "minutes_remaining": int(row.get("MINUTES_REMAINING") or 0),
                "seconds_remaining": int(row.get("SECONDS_REMAINING") or 0),
                "action_type": str(row.get("ACTION_TYPE") or ""),
                "shot_type": str(row.get("SHOT_TYPE") or ""),
                "shot_zone_basic": str(row.get("SHOT_ZONE_BASIC") or ""),
                "shot_zone_area": str(row.get("SHOT_ZONE_AREA") or ""),
                "shot_zone_range": str(row.get("SHOT_ZONE_RANGE") or ""),
                "shot_distance": int(row.get("SHOT_DISTANCE") or 0),
                "loc_x": int(row.get("LOC_X") or 0),
                "loc_y": int(row.get("LOC_Y") or 0),
                "made": bool(row.get("SHOT_MADE_FLAG", 0)),
            }
        )
    return normalized


def _select_target_teams(team_filter: tuple[str, ...]) -> list[dict[str, Any]]:
    all_teams = nba_static_teams.get_teams()
    if not team_filter:
        return sorted(all_teams, key=lambda t: t["abbreviation"])
    wanted = {abbr.upper() for abbr in team_filter}
    selected = [t for t in all_teams if t["abbreviation"].upper() in wanted]
    missing = wanted - {t["abbreviation"].upper() for t in selected}
    if missing:
        logger.warning("Unknown team abbreviations ignored: %s", ", ".join(sorted(missing)))
    return sorted(selected, key=lambda t: t["abbreviation"])


def fetch_shots(
    config: ScraperConfig,
    requester: RateLimitedRequester,
    manifest: ExportManifest,
) -> int:
    """Export per-team shot charts into `shots/<ABBR>.json`."""
    target_teams = _select_target_teams(config.teams)
    total_shots = 0

    for team in target_teams:
        abbr = str(team["abbreviation"])
        team_id = int(team["id"])
        logger.info("Fetching shot chart for %s (%s)...", abbr, config.season)

        raw_shots = requester.execute(
            f"ShotChartDetail({abbr}, {config.season})",
            lambda tid=team_id: ShotChartDetail(
                team_id=tid,
                player_id=0,
                season_nullable=config.season,
                season_type_all_star=config.season_type,
                context_measure_simple="FGA",
                timeout=config.timeout_seconds,
                proxy=config.nba_proxy,
            ).get_normalized_dict().get("Shot_Chart_Detail", []),
        )
        shots = normalize_shots(raw_shots)
        total_shots += len(shots)

        out_path = config.output_dir / "shots" / f"{abbr}.json"
        digest, size = write_json_atomic(
            out_path,
            {
                "season": config.season,
                "season_type": config.season_type,
                "team_id": team_id,
                "team_abbreviation": abbr,
                "shots": shots,
            },
        )
        manifest.record_file("shots", out_path, len(shots), digest, size)
        logger.info("Wrote %d shots for %s to %s", len(shots), abbr, out_path)

    return total_shots
