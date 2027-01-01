"""Fetch current NHL injury reports via ESPN's public NHL injuries JSON API."""

from __future__ import annotations

import logging
from typing import Any

from ...config import ScraperConfig
from ...http_client import RateLimitedRequester
from ...storage import ExportManifest, write_json_atomic
from ..espn_client import ESPN_PRIMARY_HOST, espn_get_json

logger = logging.getLogger(__name__)

ESPN_NHL_INJURIES_URL = f"https://{ESPN_PRIMARY_HOST}/apis/site/v2/sports/hockey/nhl/injuries"

NHL_TEAM_NAME_TO_ABBR: dict[str, str] = {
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
    "LA Kings": "LAK",
    "Minnesota Wild": "MIN",
    "Montreal Canadiens": "MTL",
    "Montréal Canadiens": "MTL",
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

ESPN_ABBR_TO_NHL: dict[str, str] = {
    "LA": "LAK",
    "MON": "MTL",
    "NJ": "NJD",
    "SJ": "SJS",
    "TB": "TBL",
    "CLS": "CBJ",
    "WAS": "WSH",
    "VEG": "VGK",
    "UTAH": "UTA",
}


def _str_or_none(value: Any) -> str | None:
    if value is None:
        return None
    text = str(value).strip()
    return text if text else None


def _resolve_team_abbr(team_display_name: str, athlete_team: dict[str, Any] | None) -> str:
    abbr = NHL_TEAM_NAME_TO_ABBR.get(team_display_name.strip())
    if abbr:
        return abbr
    raw_abbr = str((athlete_team or {}).get("abbreviation") or "").strip().upper()
    if not raw_abbr:
        return ""
    return ESPN_ABBR_TO_NHL.get(raw_abbr, raw_abbr)


def _format_injury_summary(details: dict[str, Any] | None) -> str | None:
    if not details:
        return None
    parts = [
        _str_or_none(details.get("side")),
        _str_or_none(details.get("type")),
        _str_or_none(details.get("detail")),
    ]
    cleaned = [p for p in parts if p and p.lower() != "not specified"]
    return " ".join(cleaned) if cleaned else None


def normalize_nhl_injuries(payload: dict[str, Any], team_filter: tuple[str, ...]) -> list[dict[str, Any]]:
    """Normalize ESPN NHL injuries JSON payload into flat player injury records."""
    wanted = {abbr.upper() for abbr in team_filter}
    normalized: list[dict[str, Any]] = []

    for team_block in payload.get("injuries", []) or []:
        team_name = str(team_block.get("displayName") or "").strip()
        for item in team_block.get("injuries", []) or []:
            athlete = item.get("athlete") or {}
            team_abbr = _resolve_team_abbr(team_name, athlete.get("team"))
            if not team_abbr:
                continue
            if wanted and team_abbr not in wanted:
                continue

            player_name = str(athlete.get("displayName") or "").strip()
            if not player_name:
                continue

            details = item.get("details") or {}
            position = (athlete.get("position") or {}).get("abbreviation")
            status = str(item.get("status") or "Day-To-Day").strip()

            normalized.append(
                {
                    "injury_id": str(item.get("id") or f"{team_abbr}-{player_name}"),
                    "team_abbreviation": team_abbr,
                    "team_name": team_name or team_abbr,
                    "player_name": player_name,
                    "position": _str_or_none(position),
                    "status": status,
                    "injury_type": _format_injury_summary(details),
                    "return_date": _str_or_none(details.get("returnDate")),
                    "short_comment": _str_or_none(item.get("shortComment")),
                    "updated_utc": _str_or_none(item.get("date")),
                }
            )

    return sorted(
        normalized,
        key=lambda r: (r["team_abbreviation"], r["status"], r["player_name"]),
    )


def fetch_nhl_injuries(
    config: ScraperConfig,
    requester: RateLimitedRequester,
    manifest: ExportManifest,
) -> list[dict[str, Any]]:
    """Export current NHL injury reports to `injuries.json`."""
    logger.info("Fetching current NHL injury reports from ESPN...")

    payload = espn_get_json(
        ESPN_NHL_INJURIES_URL,
        config.timeout_seconds,
        requester,
        "ESPN.NHL.Injuries",
        proxy=None,
    )
    injuries = normalize_nhl_injuries(payload, config.teams)

    out_path = config.output_dir / "injuries.json"
    digest, size = write_json_atomic(
        out_path,
        {
            "season": config.season,
            "fetched_utc": _str_or_none(payload.get("timestamp")),
            "injuries": injuries,
        },
    )
    manifest.record_file("nhl_injuries", out_path, len(injuries), digest, size)
    logger.info("Wrote %d NHL injury report entries to %s", len(injuries), out_path)
    return injuries
