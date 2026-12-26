"""Fetch league-wide player season stats (base, advanced, clutch, bio) and single-game box-score logs."""

from __future__ import annotations

import logging
from typing import Any

from nba_api.stats.endpoints import (
    LeagueDashPlayerBioStats,
    LeagueDashPlayerClutch,
    LeagueDashPlayerStats,
    PlayerGameLogs,
)

from ..config import ScraperConfig
from ..http_client import RateLimitedRequester
from ..storage import ExportManifest, write_json_atomic

logger = logging.getLogger(__name__)


def _int(value: Any, default: int = 0) -> int:
    if value is None or value == "":
        return default
    return int(float(value))


def _int_or_none(value: Any) -> int | None:
    if value is None or value == "":
        return None
    try:
        return int(float(value))
    except (ValueError, TypeError):
        return None


def _float(value: Any, default: float = 0.0) -> float:
    if value is None or value == "":
        return default
    return float(value)


def _float_or_none(value: Any) -> float | None:
    if value is None or value == "":
        return None
    try:
        return float(value)
    except (ValueError, TypeError):
        return None


def _str_or_none(value: Any) -> str | None:
    if value is None:
        return None
    text = str(value).strip()
    return text if text else None


def normalize_season_stats(
    base_rows: list[dict[str, Any]],
    advanced_rows: list[dict[str, Any]],
    clutch_rows: list[dict[str, Any]],
    bio_rows: list[dict[str, Any]],
) -> list[dict[str, Any]]:
    """Merge base, advanced, clutch, and bio player rows by PLAYER_ID."""
    adv_by_id = {_int(r.get("PLAYER_ID")): r for r in advanced_rows if r.get("PLAYER_ID")}
    clutch_by_id = {_int(r.get("PLAYER_ID")): r for r in clutch_rows if r.get("PLAYER_ID")}
    bio_by_id = {_int(r.get("PLAYER_ID")): r for r in bio_rows if r.get("PLAYER_ID")}

    merged: list[dict[str, Any]] = []
    for row in base_rows:
        player_id = _int(row.get("PLAYER_ID"))
        if player_id <= 0:
            continue

        adv = adv_by_id.get(player_id, {})
        clutch = clutch_by_id.get(player_id, {})
        bio = bio_by_id.get(player_id, {})

        merged.append(
            {
                "player_id": player_id,
                "player_name": str(row.get("PLAYER_NAME") or ""),
                "team_id": _int_or_none(row.get("TEAM_ID")),
                "team_abbreviation": str(row.get("TEAM_ABBREVIATION") or ""),
                "age": _float_or_none(row.get("AGE")),
                "games_played": _int(row.get("GP")),
                "wins": _int(row.get("W")),
                "losses": _int(row.get("L")),
                "win_pct": _float_or_none(row.get("W_PCT")),
                "minutes_per_game": _float(row.get("MIN")),
                "fgm": _float(row.get("FGM")),
                "fga": _float(row.get("FGA")),
                "fg_pct": _float_or_none(row.get("FG_PCT")),
                "fg3m": _float(row.get("FG3M")),
                "fg3a": _float(row.get("FG3A")),
                "fg3_pct": _float_or_none(row.get("FG3_PCT")),
                "ftm": _float(row.get("FTM")),
                "fta": _float(row.get("FTA")),
                "ft_pct": _float_or_none(row.get("FT_PCT")),
                "oreb": _float(row.get("OREB")),
                "dreb": _float(row.get("DREB")),
                "reb": _float(row.get("REB")),
                "ast": _float(row.get("AST")),
                "tov": _float(row.get("TOV")),
                "stl": _float(row.get("STL")),
                "blk": _float(row.get("BLK")),
                "pf": _float(row.get("PF")),
                "pts": _float(row.get("PTS")),
                "plus_minus": _float(row.get("PLUS_MINUS")),
                "double_doubles": _int(row.get("DD2")),
                "triple_doubles": _int(row.get("TD3")),
                # Advanced
                "off_rating": _float_or_none(adv.get("OFF_RATING")),
                "def_rating": _float_or_none(adv.get("DEF_RATING")),
                "net_rating": _float_or_none(adv.get("NET_RATING")),
                "ast_pct": _float_or_none(adv.get("AST_PCT")),
                "ast_to_ratio": _float_or_none(adv.get("AST_TO")),
                "reb_pct": _float_or_none(adv.get("REB_PCT")),
                "efg_pct": _float_or_none(adv.get("EFG_PCT")),
                "ts_pct": _float_or_none(adv.get("TS_PCT")),
                "usg_pct": _float_or_none(adv.get("USG_PCT")),
                "pace": _float_or_none(adv.get("PACE")),
                "pie": _float_or_none(adv.get("PIE")),
                # Clutch (last 5 min, <= 5 pt margin)
                "clutch_gp": _int_or_none(clutch.get("GP")),
                "clutch_min": _float_or_none(clutch.get("MIN")),
                "clutch_pts": _float_or_none(clutch.get("PTS")),
                "clutch_fg_pct": _float_or_none(clutch.get("FG_PCT")),
                "clutch_fg3_pct": _float_or_none(clutch.get("FG3_PCT")),
                "clutch_plus_minus": _float_or_none(clutch.get("PLUS_MINUS")),
                # Bio / Draft metadata
                "height": _str_or_none(bio.get("PLAYER_HEIGHT")),
                "weight": _str_or_none(bio.get("PLAYER_WEIGHT")),
                "college": _str_or_none(bio.get("COLLEGE")),
                "country": _str_or_none(bio.get("COUNTRY")),
                "draft_year": _str_or_none(bio.get("DRAFT_YEAR")),
                "draft_round": _str_or_none(bio.get("DRAFT_ROUND")),
                "draft_number": _str_or_none(bio.get("DRAFT_NUMBER")),
            }
        )

    return sorted(merged, key=lambda r: (-r["pts"], r["player_name"]))


def normalize_game_logs(raw_rows: list[dict[str, Any]]) -> list[dict[str, Any]]:
    """Normalize season-wide player single-game box-score logs."""
    normalized: list[dict[str, Any]] = []
    for row in raw_rows:
        player_id = _int(row.get("PLAYER_ID"))
        game_id = str(row.get("GAME_ID") or "").strip()
        if player_id <= 0 or not game_id:
            continue

        game_date_raw = str(row.get("GAME_DATE") or "")
        game_date = game_date_raw[:10] if len(game_date_raw) >= 10 else game_date_raw

        normalized.append(
            {
                "game_id": game_id,
                "game_date": game_date,
                "matchup": str(row.get("MATCHUP") or ""),
                "wl": _str_or_none(row.get("WL")),
                "player_id": player_id,
                "player_name": str(row.get("PLAYER_NAME") or ""),
                "team_id": _int_or_none(row.get("TEAM_ID")),
                "team_abbreviation": str(row.get("TEAM_ABBREVIATION") or ""),
                "minutes": _float(row.get("MIN")),
                "fgm": _int(row.get("FGM")),
                "fga": _int(row.get("FGA")),
                "fg3m": _int(row.get("FG3M")),
                "fg3a": _int(row.get("FG3A")),
                "ftm": _int(row.get("FTM")),
                "fta": _int(row.get("FTA")),
                "oreb": _int(row.get("OREB")),
                "dreb": _int(row.get("DREB")),
                "reb": _int(row.get("REB")),
                "ast": _int(row.get("AST")),
                "tov": _int(row.get("TOV")),
                "stl": _int(row.get("STL")),
                "blk": _int(row.get("BLK")),
                "pf": _int(row.get("PF")),
                "pts": _int(row.get("PTS")),
                "plus_minus": _int(row.get("PLUS_MINUS")),
            }
        )

    return sorted(normalized, key=lambda r: (r["game_date"], r["game_id"], r["player_id"]), reverse=True)


def fetch_player_stats(
    config: ScraperConfig,
    requester: RateLimitedRequester,
    manifest: ExportManifest,
) -> tuple[list[dict[str, Any]], list[dict[str, Any]]]:
    """Export `player_season_stats.json` and `player_game_logs.json`."""
    logger.info("Fetching league-wide Base player stats for %s...", config.season)
    base_rows = requester.execute(
        f"LeagueDashPlayerStats(Base, {config.season})",
        lambda: LeagueDashPlayerStats(
            season=config.season,
            season_type_all_star=config.season_type,
            per_mode_detailed="PerGame",
            measure_type_detailed_defense="Base",
            timeout=config.timeout_seconds,
            proxy=config.nba_proxy,
        )
        .get_normalized_dict()
        .get("LeagueDashPlayerStats", []),
    )

    logger.info("Fetching league-wide Advanced player stats for %s...", config.season)
    advanced_rows = requester.execute(
        f"LeagueDashPlayerStats(Advanced, {config.season})",
        lambda: LeagueDashPlayerStats(
            season=config.season,
            season_type_all_star=config.season_type,
            per_mode_detailed="PerGame",
            measure_type_detailed_defense="Advanced",
            timeout=config.timeout_seconds,
            proxy=config.nba_proxy,
        )
        .get_normalized_dict()
        .get("LeagueDashPlayerStats", []),
    )

    logger.info("Fetching league-wide Clutch player stats for %s...", config.season)
    clutch_rows = requester.execute(
        f"LeagueDashPlayerClutch({config.season})",
        lambda: LeagueDashPlayerClutch(
            season=config.season,
            season_type_all_star=config.season_type,
            per_mode_detailed="PerGame",
            clutch_time="Last 5 Minutes",
            point_diff="5",
            timeout=config.timeout_seconds,
            proxy=config.nba_proxy,
        )
        .get_normalized_dict()
        .get("LeagueDashPlayerClutch", []),
    )

    logger.info("Fetching league-wide Bio/Draft player stats for %s...", config.season)
    bio_rows = requester.execute(
        f"LeagueDashPlayerBioStats({config.season})",
        lambda: LeagueDashPlayerBioStats(
            season=config.season,
            season_type_all_star=config.season_type,
            per_mode_simple="PerGame",
            league_id="00",
            timeout=config.timeout_seconds,
            proxy=config.nba_proxy,
        )
        .get_normalized_dict()
        .get("LeagueDashPlayerBioStats", []),
    )

    season_stats = normalize_season_stats(base_rows, advanced_rows, clutch_rows, bio_rows)
    stats_path = config.output_dir / "player_season_stats.json"
    digest, size = write_json_atomic(
        stats_path,
        {
            "season": config.season,
            "season_type": config.season_type,
            "players": season_stats,
        },
    )
    manifest.record_file("player_season_stats", stats_path, len(season_stats), digest, size)
    logger.info("Wrote %d player season stat rows to %s", len(season_stats), stats_path)

    logger.info("Fetching season-wide player game logs for %s...", config.season)
    raw_logs = requester.execute(
        f"PlayerGameLogs({config.season})",
        lambda: PlayerGameLogs(
            season_nullable=config.season,
            season_type_nullable=config.season_type,
            timeout=config.timeout_seconds,
            proxy=config.nba_proxy,
        )
        .get_normalized_dict()
        .get("PlayerGameLogs", []),
    )
    game_logs = normalize_game_logs(raw_logs)
    logs_path = config.output_dir / "player_game_logs.json"
    log_digest, log_size = write_json_atomic(
        logs_path,
        {
            "season": config.season,
            "season_type": config.season_type,
            "logs": game_logs,
        },
    )
    manifest.record_file("player_game_logs", logs_path, len(game_logs), log_digest, log_size)
    logger.info("Wrote %d player game log rows to %s", len(game_logs), logs_path)

    return season_stats, game_logs
