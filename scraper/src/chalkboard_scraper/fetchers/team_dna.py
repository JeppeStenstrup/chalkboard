"""Fetch league-wide 30-team NBA DNA stats (Base, Advanced, Opponent, and Shot Locations)."""

from __future__ import annotations

import logging
from typing import Any

from nba_api.stats.endpoints import LeagueDashTeamShotLocations, LeagueDashTeamStats
from nba_api.stats.static import teams as nba_static_teams

from ..config import ScraperConfig
from ..http_client import RateLimitedRequester
from ..storage import ExportManifest, write_json_atomic

logger = logging.getLogger(__name__)


def _int(value: Any, default: int = 0) -> int:
    if value is None or value == "":
        return default
    try:
        return int(float(value))
    except (ValueError, TypeError):
        return default


def _float_or_none(value: Any) -> float | None:
    if value is None or value == "":
        return None
    try:
        return float(value)
    except (ValueError, TypeError):
        return None


def _pct(value: float | None) -> float | None:
    """Normalize NBA API decimal ratios (e.g. 0.452) to 0-100 percentages when needed."""
    if value is None:
        return None
    return round(value * 100.0, 2) if 0.0 <= value <= 1.0 else round(value, 2)


def _ratio_pct(num: float | None, den: float | None) -> float | None:
    if num is None or den is None or den <= 0:
        return None
    return round((num / den) * 100.0, 2)


def _team_abbr_lookup() -> dict[int, str]:
    return {
        int(t["id"]): str(t["abbreviation"]).upper()
        for t in nba_static_teams.get_teams()
        if t.get("id") and t.get("abbreviation")
    }


def _parse_shot_locations(payload: dict[str, Any]) -> dict[int, dict[str, dict[str, float]]]:
    """Parse LeagueDashTeamShotLocations multi-header resultSet into team_id -> zone -> {fgm, fga, fg_pct}."""
    result_sets = payload.get("resultSets")
    if isinstance(result_sets, list):
        rs = result_sets[0] if result_sets else {}
    elif isinstance(result_sets, dict):
        rs = result_sets
    else:
        return {}

    headers = rs.get("headers") or []
    rows = rs.get("rowSet") or []
    if len(headers) < 2 or not rows:
        return {}

    cat_hdr = headers[0]
    zone_names: list[str] = list(cat_hdr.get("columnNames") or [])
    col_span = int(cat_hdr.get("columnSpan") or 3)
    cols_to_skip = int(cat_hdr.get("columnsToSkip") or 2)

    parsed: dict[int, dict[str, dict[str, float]]] = {}
    for row in rows:
        if len(row) < cols_to_skip:
            continue
        team_id = _int(row[0])
        if team_id <= 0:
            continue
        zones: dict[str, dict[str, float]] = {}
        for idx, zone_name in enumerate(zone_names):
            base = cols_to_skip + idx * col_span
            if base + 2 >= len(row):
                break
            fgm = _float_or_none(row[base]) or 0.0
            fga = _float_or_none(row[base + 1]) or 0.0
            fg_pct = _float_or_none(row[base + 2])
            zones[zone_name] = {
                "fgm": fgm,
                "fga": fga,
                "fg_pct": _pct(fg_pct) if fg_pct is not None else (_ratio_pct(fgm, fga) or 0.0),
            }
        parsed[team_id] = zones
    return parsed


def _extract_zone_profile(zones: dict[str, dict[str, float]] | None) -> dict[str, float | None]:
    if not zones:
        return {
            "rim_freq_pct": None,
            "rim_fg_pct": None,
            "paint_non_ra_freq_pct": None,
            "paint_non_ra_fg_pct": None,
            "mid_freq_pct": None,
            "mid_fg_pct": None,
            "corner3_freq_pct": None,
            "corner3_fg_pct": None,
            "atb3_freq_pct": None,
            "atb3_fg_pct": None,
        }

    ra = zones.get("Restricted Area", {})
    paint = zones.get("In The Paint (Non-RA)", {})
    mid = zones.get("Mid-Range", {})
    lc3 = zones.get("Left Corner 3", {})
    rc3 = zones.get("Right Corner 3", {})
    atb3 = zones.get("Above the Break 3", {})
    bc = zones.get("Backcourt", {})

    ra_fga = ra.get("fga", 0.0)
    ra_fgm = ra.get("fgm", 0.0)
    paint_fga = paint.get("fga", 0.0)
    paint_fgm = paint.get("fgm", 0.0)
    mid_fga = mid.get("fga", 0.0)
    mid_fgm = mid.get("fgm", 0.0)
    c3_fga = lc3.get("fga", 0.0) + rc3.get("fga", 0.0)
    c3_fgm = lc3.get("fgm", 0.0) + rc3.get("fgm", 0.0)
    atb3_fga = atb3.get("fga", 0.0)
    atb3_fgm = atb3.get("fgm", 0.0)
    total_fga = ra_fga + paint_fga + mid_fga + c3_fga + atb3_fga + bc.get("fga", 0.0)

    return {
        "rim_freq_pct": _ratio_pct(ra_fga, total_fga),
        "rim_fg_pct": _ratio_pct(ra_fgm, ra_fga),
        "paint_non_ra_freq_pct": _ratio_pct(paint_fga, total_fga),
        "paint_non_ra_fg_pct": _ratio_pct(paint_fgm, paint_fga),
        "mid_freq_pct": _ratio_pct(mid_fga, total_fga),
        "mid_fg_pct": _ratio_pct(mid_fgm, mid_fga),
        "corner3_freq_pct": _ratio_pct(c3_fga, total_fga),
        "corner3_fg_pct": _ratio_pct(c3_fgm, c3_fga),
        "atb3_freq_pct": _ratio_pct(atb3_fga, total_fga),
        "atb3_fg_pct": _ratio_pct(atb3_fgm, atb3_fga),
    }


def normalize_team_dna_stats(
    base_rows: list[dict[str, Any]],
    adv_rows: list[dict[str, Any]],
    opp_rows: list[dict[str, Any]],
    off_zones: dict[int, dict[str, dict[str, float]]],
    def_zones: dict[int, dict[str, dict[str, float]]],
) -> list[dict[str, Any]]:
    """Merge 5 NBA team endpoints into one normalized record per team."""
    abbr_map = _team_abbr_lookup()
    adv_by_id = {_int(r.get("TEAM_ID")): r for r in adv_rows if _int(r.get("TEAM_ID")) > 0}
    opp_by_id = {_int(r.get("TEAM_ID")): r for r in opp_rows if _int(r.get("TEAM_ID")) > 0}

    records: list[dict[str, Any]] = []
    for base in base_rows:
        team_id = _int(base.get("TEAM_ID"))
        if team_id <= 0:
            continue
        abbr = abbr_map.get(team_id)
        if not abbr:
            continue

        adv = adv_by_id.get(team_id, {})
        opp = opp_by_id.get(team_id, {})
        off_z = _extract_zone_profile(off_zones.get(team_id))
        def_z = _extract_zone_profile(def_zones.get(team_id))

        fga = _float_or_none(base.get("FGA"))
        fg3a = _float_or_none(base.get("FG3A"))
        fta = _float_or_none(base.get("FTA"))
        opp_fga = _float_or_none(opp.get("OPP_FGA"))
        opp_fgm = _float_or_none(opp.get("OPP_FGM"))
        opp_fg3a = _float_or_none(opp.get("OPP_FG3A"))
        opp_fg3m = _float_or_none(opp.get("OPP_FG3M"))
        opp_fta = _float_or_none(opp.get("OPP_FTA"))
        opp_efg = (
            round(((opp_fgm + 0.5 * opp_fg3m) / opp_fga) * 100.0, 2)
            if opp_fgm is not None and opp_fg3m is not None and opp_fga and opp_fga > 0
            else None
        )

        records.append(
            {
                "team_id": team_id,
                "team_abbreviation": abbr,
                "team_name": str(base.get("TEAM_NAME") or abbr),
                "games_played": _int(base.get("GP")),
                "wins": _int(base.get("W")),
                "losses": _int(base.get("L")),
                # Efficiency & Pace
                "off_rating": _float_or_none(adv.get("OFF_RATING")),
                "def_rating": _float_or_none(adv.get("DEF_RATING")),
                "net_rating": _float_or_none(adv.get("NET_RATING")),
                "pace": _float_or_none(adv.get("PACE")),
                "efg_pct": _pct(_float_or_none(adv.get("EFG_PCT"))),
                "ts_pct": _pct(_float_or_none(adv.get("TS_PCT"))),
                "ast_pct": _pct(_float_or_none(adv.get("AST_PCT"))),
                "oreb_pct": _pct(_float_or_none(adv.get("OREB_PCT"))),
                "dreb_pct": _pct(_float_or_none(adv.get("DREB_PCT"))),
                "tov_pct": _pct(_float_or_none(adv.get("TM_TOV_PCT"))),
                # Offensive rates & volume
                "pts_per_game": _float_or_none(base.get("PTS")),
                "fg3a_rate_pct": _ratio_pct(fg3a, fga),
                "fg3_pct": _pct(_float_or_none(base.get("FG3_PCT"))),
                "ft_rate_pct": _ratio_pct(fta, fga),
                "stl_per_game": _float_or_none(base.get("STL")),
                "blk_per_game": _float_or_none(base.get("BLK")),
                # Defensive / Opponent rates
                "opp_pts_per_game": _float_or_none(opp.get("OPP_PTS")),
                "opp_efg_pct": opp_efg,
                "opp_fg3a_rate_pct": _ratio_pct(opp_fg3a, opp_fga),
                "opp_fg3_pct": _pct(_float_or_none(opp.get("OPP_FG3_PCT"))),
                "opp_ft_rate_pct": _ratio_pct(opp_fta, opp_fga),
                "opp_tov_per_game": _float_or_none(opp.get("OPP_TOV")),
                "opp_oreb_per_game": _float_or_none(opp.get("OPP_OREB")),
                # Offensive shot-zone profile
                "off_rim_freq_pct": off_z["rim_freq_pct"],
                "off_rim_fg_pct": off_z["rim_fg_pct"],
                "off_paint_non_ra_freq_pct": off_z["paint_non_ra_freq_pct"],
                "off_paint_non_ra_fg_pct": off_z["paint_non_ra_fg_pct"],
                "off_mid_freq_pct": off_z["mid_freq_pct"],
                "off_mid_fg_pct": off_z["mid_fg_pct"],
                "off_corner3_freq_pct": off_z["corner3_freq_pct"],
                "off_corner3_fg_pct": off_z["corner3_fg_pct"],
                "off_atb3_freq_pct": off_z["atb3_freq_pct"],
                "off_atb3_fg_pct": off_z["atb3_fg_pct"],
                # Defensive shot-zone profile (Paint Wall = low opp_rim_freq_pct, Rim Deterrence = low opp_rim_fg_pct)
                "opp_rim_freq_pct": def_z["rim_freq_pct"],
                "opp_rim_fg_pct": def_z["rim_fg_pct"],
                "opp_paint_non_ra_freq_pct": def_z["paint_non_ra_freq_pct"],
                "opp_paint_non_ra_fg_pct": def_z["paint_non_ra_fg_pct"],
                "opp_mid_freq_pct": def_z["mid_freq_pct"],
                "opp_mid_fg_pct": def_z["mid_fg_pct"],
                "opp_corner3_freq_pct": def_z["corner3_freq_pct"],
                "opp_corner3_fg_pct": def_z["corner3_fg_pct"],
                "opp_atb3_freq_pct": def_z["atb3_freq_pct"],
                "opp_atb3_fg_pct": def_z["atb3_fg_pct"],
            }
        )

    records.sort(key=lambda r: r["team_abbreviation"])
    return records


def fetch_team_dna_stats(
    config: ScraperConfig,
    requester: RateLimitedRequester,
    manifest: ExportManifest,
) -> list[dict[str, Any]]:
    """Export `team_dna.json` with full 30-team offensive and defensive DNA splits."""
    logger.info("Fetching 30-team NBA DNA splits for %s (%s)...", config.season, config.season_type)

    base_rows = requester.execute(
        f"LeagueDashTeamStats.Base({config.season})",
        lambda: LeagueDashTeamStats(
            season=config.season,
            season_type_all_star=config.season_type,
            measure_type_detailed_defense="Base",
            per_mode_detailed="PerGame",
            timeout=config.timeout_seconds,
            proxy=config.nba_proxy,
        ).get_normalized_dict().get("LeagueDashTeamStats", []),
    )
    adv_rows = requester.execute(
        f"LeagueDashTeamStats.Advanced({config.season})",
        lambda: LeagueDashTeamStats(
            season=config.season,
            season_type_all_star=config.season_type,
            measure_type_detailed_defense="Advanced",
            per_mode_detailed="PerGame",
            timeout=config.timeout_seconds,
            proxy=config.nba_proxy,
        ).get_normalized_dict().get("LeagueDashTeamStats", []),
    )
    opp_rows = requester.execute(
        f"LeagueDashTeamStats.Opponent({config.season})",
        lambda: LeagueDashTeamStats(
            season=config.season,
            season_type_all_star=config.season_type,
            measure_type_detailed_defense="Opponent",
            per_mode_detailed="PerGame",
            timeout=config.timeout_seconds,
            proxy=config.nba_proxy,
        ).get_normalized_dict().get("LeagueDashTeamStats", []),
    )
    off_loc_dict = requester.execute(
        f"LeagueDashTeamShotLocations.Base({config.season})",
        lambda: LeagueDashTeamShotLocations(
            season=config.season,
            season_type_all_star=config.season_type,
            measure_type_simple="Base",
            per_mode_detailed="PerGame",
            distance_range="By Zone",
            timeout=config.timeout_seconds,
            proxy=config.nba_proxy,
        ).get_dict(),
    )
    def_loc_dict = requester.execute(
        f"LeagueDashTeamShotLocations.Opponent({config.season})",
        lambda: LeagueDashTeamShotLocations(
            season=config.season,
            season_type_all_star=config.season_type,
            measure_type_simple="Opponent",
            per_mode_detailed="PerGame",
            distance_range="By Zone",
            timeout=config.timeout_seconds,
            proxy=config.nba_proxy,
        ).get_dict(),
    )

    off_zones = _parse_shot_locations(off_loc_dict)
    def_zones = _parse_shot_locations(def_loc_dict)
    teams = normalize_team_dna_stats(base_rows, adv_rows, opp_rows, off_zones, def_zones)

    out_path = config.output_dir / "team_dna.json"
    digest, size = write_json_atomic(
        out_path,
        {
            "season": config.season,
            "season_type": config.season_type,
            "teams": teams,
        },
    )
    manifest.record_file("team_dna", out_path, len(teams), digest, size)
    logger.info("Wrote %d team DNA records to %s", len(teams), out_path)
    return teams
