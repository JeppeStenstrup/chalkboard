"""Fetch league-wide NBA player tracking passing stats (Potential AST, Secondary AST, Passes Made)."""

from __future__ import annotations

import logging
from typing import Any

from nba_api.stats.endpoints import LeagueDashPtStats

from ..config import ScraperConfig
from ..http_client import RateLimitedRequester
from ..storage import ExportManifest, write_json_atomic

logger = logging.getLogger(__name__)


def _int(value: Any, default: int = 0) -> int:
    if value is None or value == "":
        return default
    return int(float(value))


def _float_or_none(value: Any) -> float | None:
    if value is None or value == "":
        return None
    try:
        return float(value)
    except (ValueError, TypeError):
        return None


def normalize_passing_stats(raw_rows: list[dict[str, Any]]) -> list[dict[str, Any]]:
    """Normalize LeagueDashPtStats (Passing) player rows."""
    records: list[dict[str, Any]] = []
    for row in raw_rows:
        player_id = _int(row.get("PLAYER_ID"))
        if player_id <= 0:
            continue

        records.append(
            {
                "player_id": player_id,
                "player_name": str(row.get("PLAYER_NAME") or ""),
                "team_id": _int(row.get("TEAM_ID")) or None,
                "team_abbreviation": str(row.get("TEAM_ABBREVIATION") or ""),
                "games_played": _int(row.get("GP")),
                "passes_made": _float_or_none(row.get("PASSES_MADE")),
                "passes_received": _float_or_none(row.get("PASSES_RECEIVED")),
                "ast": _float_or_none(row.get("AST")),
                "secondary_ast": _float_or_none(row.get("SECONDARY_AST")),
                "potential_ast": _float_or_none(row.get("POTENTIAL_AST")),
                "ast_points_created": _float_or_none(row.get("AST_POINTS_CREATED")),
                "ast_adj": _float_or_none(row.get("AST_ADJ")),
                "ast_to_pass_pct": _float_or_none(row.get("AST_TO_PASS_PCT")),
                "ast_to_pass_pct_adj": _float_or_none(row.get("AST_TO_PASS_PCT_ADJ")),
            }
        )

    records.sort(key=lambda r: (r["potential_ast"] or 0.0, r["ast"] or 0.0), reverse=True)
    return records


def fetch_passing_stats(
    config: ScraperConfig,
    requester: RateLimitedRequester,
    manifest: ExportManifest,
) -> list[dict[str, Any]]:
    """Export `player_passing_stats.json` via LeagueDashPtStats(Passing)."""
    logger.info("Fetching LeagueDashPtStats (Passing) for %s (%s)...", config.season, config.season_type)
    raw = requester.execute(
        f"LeagueDashPtStats.Passing({config.season})",
        lambda: LeagueDashPtStats(
            season=config.season,
            season_type_all_star=config.season_type,
            pt_measure_type="Passing",
            player_or_team="Player",
            per_mode_simple="PerGame",
            timeout=config.timeout_seconds,
            proxy=config.nba_proxy,
        ).get_normalized_dict().get("LeagueDashPtStats", []),
    )
    players = normalize_passing_stats(raw)

    out_path = config.output_dir / "player_passing_stats.json"
    digest, size = write_json_atomic(
        out_path,
        {
            "season": config.season,
            "season_type": config.season_type,
            "players": players,
        },
    )
    manifest.record_file("player_passing_stats", out_path, len(players), digest, size)
    logger.info("Wrote %d passing stat records to %s", len(players), out_path)
    return players
