"""Extract per-team NBA shot charts from cached ESPN game summaries (no stats.nba.com required)."""

from __future__ import annotations

import logging
from typing import Any

from nba_api.stats.static import teams as nba_static_teams

from ..config import ScraperConfig
from ..http_client import RateLimitedRequester
from ..storage import ExportManifest, write_json_atomic
from .espn_client import (
    canonical_team_id,
    classify_nba_shot_zone,
    espn_coord_to_nba_loc,
    format_iso_clock,
    get_or_fetch_game_summary,
    load_cached_schedule_games,
    normalize_espn_abbr,
)
from .schedule import fetch_schedule

logger = logging.getLogger(__name__)


def _int_or_none(value: Any) -> int | None:
    if value is None or value == "":
        return None
    try:
        return int(value)
    except (TypeError, ValueError):
        return None


def _build_team_and_athlete_maps(summary: dict[str, Any]) -> tuple[dict[str, tuple[int, str]], dict[int, str]]:
    team_map: dict[str, tuple[int, str]] = {}
    for comp in (summary.get("header") or {}).get("competitions") or []:
        for c in comp.get("competitors") or []:
            team = c.get("team") or {}
            espn_id = str(team.get("id") or "").strip()
            abbr = normalize_espn_abbr(team.get("abbreviation"))
            nba_id = canonical_team_id(abbr)
            if espn_id and nba_id:
                team_map[espn_id] = (nba_id, abbr)

    athlete_names: dict[int, str] = {}
    for team_blk in (summary.get("boxscore") or {}).get("players") or []:
        for stat_grp in team_blk.get("statistics") or []:
            for entry in stat_grp.get("athletes") or []:
                ath = entry.get("athlete") or {}
                aid = _int_or_none(ath.get("id"))
                name = str(ath.get("displayName") or ath.get("shortName") or "").strip()
                if aid and name:
                    athlete_names[aid] = name

    return team_map, athlete_names


def fetch_shots(
    config: ScraperConfig,
    requester: RateLimitedRequester,
    manifest: ExportManifest,
) -> int:
    """Export per-team shot charts into `shots/<ABBR>.json` from ESPN game summaries."""
    games = load_cached_schedule_games(config)
    if not games:
        fetch_schedule(config, requester, manifest)
        games = load_cached_schedule_games(config)

    all_teams = sorted(nba_static_teams.get_teams(), key=lambda t: t["abbreviation"])
    wanted = {abbr.upper() for abbr in config.teams}
    target_teams = [t for t in all_teams if not wanted or str(t["abbreviation"]).upper() in wanted]

    shots_by_abbr: dict[str, list[dict[str, Any]]] = {str(t["abbreviation"]).upper(): [] for t in target_teams}
    team_id_by_abbr: dict[str, int] = {str(t["abbreviation"]).upper(): int(t["id"]) for t in target_teams}

    # Cap fetches only when max_games > 0 and summaries aren't cached; cached summaries are always included.
    summary_cache_dir = config.output_dir / ".espn_summaries"
    fetched_new = 0
    fetch_cap = config.max_games if config.max_games > 0 else len(games)

    for game in games:
        game_id = game["game_id"]
        home_abbr = str(game.get("home_team_abbreviation") or "").upper()
        away_abbr = str(game.get("away_team_abbreviation") or "").upper()
        if wanted and home_abbr not in wanted and away_abbr not in wanted:
            continue

        cached_file = summary_cache_dir / f"{game_id}.json"
        if not cached_file.exists():
            if fetched_new >= fetch_cap:
                continue
            fetched_new += 1

        summary = get_or_fetch_game_summary(game_id, config, requester, is_final=True)
        if summary is None:
            continue

        team_map, athlete_names = _build_team_and_athlete_maps(summary)
        game_date = str(game.get("game_date") or "").replace("-", "")

        for idx, play in enumerate(summary.get("plays") or [], start=1):
            if not play.get("shootingPlay"):
                continue
            play_type = str((play.get("type") or {}).get("text") or "").strip()
            description = str(play.get("text") or "").strip()
            if "free throw" in play_type.lower() or "free throw" in description.lower():
                continue

            loc = espn_coord_to_nba_loc(play.get("coordinate"))
            if loc is None:
                continue

            espn_tid = str((play.get("team") or {}).get("id") or "").strip()
            mapped = team_map.get(espn_tid)
            if not mapped:
                continue
            nba_tid, abbr = mapped
            if abbr not in shots_by_abbr:
                continue

            participants = play.get("participants") or []
            player_id = _int_or_none((participants[0].get("athlete") or {}).get("id")) if participants else None
            if not player_id:
                continue
            player_name = athlete_names.get(player_id, "")

            period = int((play.get("period") or {}).get("number") or 0)
            _, secs_rem = format_iso_clock((play.get("clock") or {}).get("displayValue"))
            mins_rem = int(secs_rem // 60) if secs_rem is not None else 0
            sec_part = int(secs_rem % 60) if secs_rem is not None else 0

            is_three = play.get("scoreValue") == 3 or "three point" in description.lower() or "3-pt" in description.lower()
            loc_x, loc_y = loc
            zone_basic, zone_area, zone_range, dist_ft = classify_nba_shot_zone(loc_x, loc_y, is_three)

            shots_by_abbr[abbr].append(
                {
                    "game_id": game_id,
                    "game_event_id": idx,
                    "game_date": game_date,
                    "player_id": player_id,
                    "player_name": player_name,
                    "team_id": nba_tid,
                    "period": period,
                    "minutes_remaining": mins_rem,
                    "seconds_remaining": sec_part,
                    "action_type": play_type or ("3PT Jump Shot" if is_three else "Jump Shot"),
                    "shot_type": "3PT Field Goal" if is_three else "2PT Field Goal",
                    "shot_zone_basic": zone_basic,
                    "shot_zone_area": zone_area,
                    "shot_zone_range": zone_range,
                    "shot_distance": dist_ft,
                    "loc_x": loc_x,
                    "loc_y": loc_y,
                    "made": bool(play.get("scoringPlay")),
                }
            )

    total_shots = 0
    for abbr, shots in shots_by_abbr.items():
        total_shots += len(shots)
        out_path = config.output_dir / "shots" / f"{abbr}.json"
        digest, size = write_json_atomic(
            out_path,
            {
                "season": config.season,
                "season_type": config.season_type,
                "team_id": team_id_by_abbr[abbr],
                "team_abbreviation": abbr,
                "shots": shots,
            },
        )
        manifest.record_file("shots", out_path, len(shots), digest, size)
        logger.info("Wrote %d shots for %s to %s", len(shots), abbr, out_path)

    return total_shots
