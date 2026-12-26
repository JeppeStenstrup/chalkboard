"""Fetch NHL 32-team advanced stats (PP%, PK%, FO%, SF/G, SA/G) and per-game team logs."""

from __future__ import annotations

from datetime import date, timedelta
import json
import logging
from typing import Any

import requests

from ...config import ScraperConfig
from ...http_client import RateLimitedRequester
from ...storage import ExportManifest, write_json_atomic
from .teams import NHL_HEADERS, NHL_WEB_BASE, _float_or_none, _int, _localized, nhl_season_id

logger = logging.getLogger(__name__)

NHL_STATS_TEAM_URL = "https://api.nhle.com/stats/rest/en/team/summary"
NHL_STATS_TEAM_PP_URL = "https://api.nhle.com/stats/rest/en/team/powerplay"

# Fallback map in case standings/now or schedule didn't cover a team ID or name
NHL_FULLNAME_TO_ABBR: dict[str, str] = {
    "Anaheim Ducks": "ANA",
    "Boston Bruins": "BOS",
    "Buffalo Sabres": "BUF",
    "Calgary Flames": "CGY",
    "Carolina Hurricanes": "CAR",
    "Chicago Blackhawks": "CHI",
    "Colorado Avalanche": "COL",
    "Columbus Blue Jackets": "CBJ",
    "Dallas Stars": "DAL",
    "Detroit Red Wings": "DET",
    "Edmonton Oilers": "EDM",
    "Florida Panthers": "FLA",
    "Los Angeles Kings": "LAK",
    "Minnesota Wild": "MIN",
    "Montréal Canadiens": "MTL",
    "Montreal Canadiens": "MTL",
    "Nashville Predators": "NSH",
    "New Jersey Devils": "NJD",
    "New York Islanders": "NYI",
    "New York Rangers": "NYR",
    "Ottawa Senators": "OTT",
    "Philadelphia Flyers": "PHI",
    "Pittsburgh Penguins": "PIT",
    "San Jose Sharks": "SJS",
    "Seattle Kraken": "SEA",
    "St. Louis Blues": "STL",
    "Tampa Bay Lightning": "TBL",
    "Toronto Maple Leafs": "TOR",
    "Utah Hockey Club": "UTA",
    "Utah Mammoth": "UTA",
    "Vancouver Canucks": "VAN",
    "Vegas Golden Knights": "VGK",
    "Washington Capitals": "WSH",
    "Winnipeg Jets": "WPG",
}


def _pct_100(val: Any) -> float | None:
    f = _float_or_none(val)
    if f is None:
        return None
    return round(f * 100.0, 2) if 0.0 <= f <= 1.0 else round(f, 2)


def _get_json(session: requests.Session, url: str, params: dict[str, Any] | None, timeout: int) -> dict[str, Any]:
    resp = session.get(url, params=params, timeout=timeout)
    resp.raise_for_status()
    return resp.json()


def _load_existing_team_logs(out_path: Any) -> dict[tuple[str, str], dict[str, Any]]:
    if not out_path.exists():
        return {}
    try:
        payload = json.loads(out_path.read_text(encoding="utf-8"))
        existing: dict[tuple[str, str], dict[str, Any]] = {}
        for item in payload.get("logs", []) or []:
            gid = str(item.get("game_id") or "").strip()
            abbr = str(item.get("team_abbreviation") or "").strip().upper()
            if gid and abbr:
                existing[(gid, abbr)] = item
        return existing
    except Exception:
        return {}


def _resolve_team_abbr(row: dict[str, Any], id_to_abbr: dict[int, str]) -> str:
    tid = _int(row.get("teamId"))
    if tid in id_to_abbr:
        return id_to_abbr[tid]
    full = str(row.get("teamFullName") or "").strip()
    if full in NHL_FULLNAME_TO_ABBR:
        return NHL_FULLNAME_TO_ABBR[full]
    return ""


def fetch_nhl_team_stats(
    config: ScraperConfig,
    requester: RateLimitedRequester,
    manifest: ExportManifest,
) -> tuple[list[dict[str, Any]], list[dict[str, Any]]]:
    """Export `team_stats.json` and `team_game_logs.json` from api.nhle.com/stats/rest/en/team/summary."""
    session = requests.Session()
    session.headers.update(NHL_HEADERS)
    season_id = nhl_season_id(config.season)

    # 1. Build teamId -> abbreviation from schedule.json if available, and home/road splits from standings/now
    id_to_abbr: dict[int, str] = {}
    sched_path = config.output_dir / "schedule.json"
    if sched_path.exists():
        try:
            sched_data = json.loads(sched_path.read_text(encoding="utf-8"))
            for g in sched_data.get("games", []) or []:
                hid = _int(g.get("home_team_id"))
                aid = _int(g.get("away_team_id"))
                habbr = str(g.get("home_team_abbreviation") or "").upper()
                aabbr = str(g.get("away_team_abbreviation") or "").upper()
                if hid > 0 and habbr:
                    id_to_abbr[hid] = habbr
                if aid > 0 and aabbr:
                    id_to_abbr[aid] = aabbr
        except Exception:
            pass

    standings_by_abbr: dict[str, dict[str, Any]] = {}
    try:
        standings_payload = requester.execute(
            "NHL.StandingsSplits",
            lambda: _get_json(session, f"{NHL_WEB_BASE}/standings/now", None, config.timeout_seconds),
        )
        for row in standings_payload.get("standings", []) or []:
            abbr = _localized(row.get("teamAbbrev")).upper()
            if abbr:
                standings_by_abbr[abbr] = row
    except Exception as exc:
        logger.warning("Failed to fetch standings splits (%s); continuing.", exc)

    # 2. Season team summary (PP%, PK%, FO%, SF/G, SA/G)
    logger.info("Fetching NHL 32-team advanced season stats for %s...", config.season)
    cayenne = f"gameTypeId=2 and seasonId<={season_id} and seasonId>={season_id}"
    summary_payload = requester.execute(
        f"NHL.TeamSummary({season_id})",
        lambda: _get_json(
            session,
            NHL_STATS_TEAM_URL,
            {
                "isAggregate": "false",
                "isGame": "false",
                "sort": '[{"property":"points","direction":"DESC"},{"property":"wins","direction":"DESC"},{"property":"teamId","direction":"ASC"}]',
                "start": 0,
                "limit": 50,
                "cayenneExp": cayenne,
            },
            config.timeout_seconds,
        ),
    )

    wanted = {t.upper() for t in config.teams}
    team_stats: list[dict[str, Any]] = []
    for row in summary_payload.get("data", []) or []:
        abbr = _resolve_team_abbr(row, id_to_abbr)
        if not abbr:
            continue
        if wanted and abbr not in wanted:
            continue

        tid = _int(row.get("teamId"))
        if tid > 0 and abbr:
            id_to_abbr[tid] = abbr

        st = standings_by_abbr.get(abbr, {})
        team_stats.append(
            {
                "abbreviation": abbr,
                "games_played": _int(row.get("gamesPlayed")),
                "wins": _int(row.get("wins")),
                "losses": _int(row.get("losses")),
                "ot_losses": _int(row.get("otLosses")),
                "points": _int(row.get("points")),
                "home_wins": _int(st.get("homeWins")),
                "home_losses": _int(st.get("homeLosses")),
                "home_ot_losses": _int(st.get("homeOtLosses")),
                "away_wins": _int(st.get("roadWins")),
                "away_losses": _int(st.get("roadLosses")),
                "away_ot_losses": _int(st.get("roadOtLosses")),
                "goals_for_per_game": _float_or_none(row.get("goalsForPerGame")),
                "goals_against_per_game": _float_or_none(row.get("goalsAgainstPerGame")),
                "shots_for_per_game": _float_or_none(row.get("shotsForPerGame")),
                "shots_against_per_game": _float_or_none(row.get("shotsAgainstPerGame")),
                "power_play_pct": _pct_100(row.get("powerPlayPct")),
                "penalty_kill_pct": _pct_100(row.get("penaltyKillPct")),
                "faceoff_win_pct": _pct_100(row.get("faceoffWinPct")),
            }
        )

    team_stats.sort(key=lambda t: t["abbreviation"])
    team_stats_path = config.output_dir / "team_stats.json"
    ts_digest, ts_size = write_json_atomic(
        team_stats_path,
        {"season": config.season, "teams": team_stats},
    )
    manifest.record_file("nhl_team_stats", team_stats_path, len(team_stats), ts_digest, ts_size)
    logger.info("Wrote %d NHL team stats to %s", len(team_stats), team_stats_path)

    # 3. Per-game team logs (limit=100 per page; API rejects gameDate>= filters)
    logs_path = config.output_dir / "team_game_logs.json"
    merged_logs = _load_existing_team_logs(logs_path)

    # Fetch per-game PP opportunities & PP goals so team_game_logs have exact PP/PK counts
    pp_map: dict[tuple[str, str], tuple[int, int]] = {}
    pp_start = 0
    pp_page_size = 100
    try:
        while True:
            pp_payload = requester.execute(
                f"NHL.TeamGamePP({season_id}, start={pp_start})",
                lambda s=pp_start: _get_json(
                    session,
                    NHL_STATS_TEAM_PP_URL,
                    {
                        "isAggregate": "false",
                        "isGame": "true",
                        "sort": '[{"property":"powerPlayPct","direction":"DESC"},{"property":"teamId","direction":"ASC"}]',
                        "start": s,
                        "limit": pp_page_size,
                        "cayenneExp": cayenne,
                    },
                    config.timeout_seconds,
                ),
            )
            pp_rows = pp_payload.get("data", []) or []
            for prow in pp_rows:
                gid = str(prow.get("gameId") or "").strip()
                abbr = _resolve_team_abbr(prow, id_to_abbr)
                if gid and abbr:
                    pp_map[(gid, abbr)] = (
                        _int(prow.get("powerPlayGoalsFor")),
                        _int(prow.get("ppOpportunities")),
                    )
            if len(pp_rows) < pp_page_size:
                break
            pp_start += pp_page_size
    except Exception as exc:
        logger.warning("Failed fetching NHL team per-game powerplay stats (%s); continuing without PP/PK counts.", exc)

    start = 0
    page_size = 100
    while True:
        payload = requester.execute(
            f"NHL.TeamGameLogs({season_id}, start={start})",
            lambda s=start: _get_json(
                session,
                NHL_STATS_TEAM_URL,
                {
                    "isAggregate": "false",
                    "isGame": "true",
                    "sort": '[{"property":"points","direction":"DESC"},{"property":"wins","direction":"DESC"},{"property":"teamId","direction":"ASC"}]',
                    "start": s,
                    "limit": page_size,
                    "cayenneExp": cayenne,
                },
                config.timeout_seconds,
            ),
        )
        rows = payload.get("data", []) or []
        for row in rows:
            gid = str(row.get("gameId") or "").strip()
            abbr = _resolve_team_abbr(row, id_to_abbr)
            opp = str(row.get("opponentTeamAbbrev") or "").upper()
            if not gid or not abbr:
                continue
            if wanted and abbr not in wanted:
                continue

            gf = _int(row.get("goalsFor"))
            ga = _int(row.get("goalsAgainst"))
            wins = _int(row.get("wins"))
            ot_losses = _int(row.get("otLosses"))
            hr = str(row.get("homeRoad") or "").upper()
            pp_gf, pp_opps = pp_map.get((gid, abbr), (0, 0))
            pk_ga, pk_sh = pp_map.get((gid, opp), (0, 0))

            merged_logs[(gid, abbr)] = {
                "game_id": gid,
                "game_date": str(row.get("gameDate") or "")[:10],
                "team_abbreviation": abbr,
                "opponent_abbreviation": opp,
                "is_home": hr == "H",
                "goals_for": gf,
                "goals_against": ga,
                "shots_for": _int(row.get("shotsForPerGame")) if row.get("shotsForPerGame") is not None else _int(row.get("shotsFor")),
                "shots_against": _int(row.get("shotsAgainstPerGame")) if row.get("shotsAgainstPerGame") is not None else _int(row.get("shotsAgainst")),
                "pp_goals": pp_gf,
                "pp_opportunities": pp_opps,
                "pk_goals_against": pk_ga,
                "pk_times_shorthanded": pk_sh,
                "faceoff_win_pct": _pct_100(row.get("faceoffWinPct")),
                "won": wins > 0,
                "ot_loss": ot_losses > 0,
            }

        if len(rows) < page_size:
            break
        start += page_size

    logs_list = sorted(
        merged_logs.values(),
        key=lambda r: (r["game_date"], r["game_id"], r["team_abbreviation"]),
        reverse=True,
    )
    tl_digest, tl_size = write_json_atomic(
        logs_path,
        {"season": config.season, "logs": logs_list},
    )
    manifest.record_file("nhl_team_game_logs", logs_path, len(logs_list), tl_digest, tl_size)
    logger.info("Wrote %d NHL team game logs to %s", len(logs_list), logs_path)

    return team_stats, logs_list
