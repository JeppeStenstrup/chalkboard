"""Fetch current NBA injury reports via ESPN's public NBA injuries JSON API."""

from __future__ import annotations

import logging
from typing import Any

import requests

from ..config import ScraperConfig
from ..errors import ScraperFatalError
from ..http_client import RateLimitedRequester
from ..storage import ExportManifest, write_json_atomic

logger = logging.getLogger(__name__)

ESPN_INJURIES_URL = "https://site.api.espn.com/apis/site/v2/sports/basketball/nba/injuries"

ESPN_HEADERS: dict[str, str] = {
    "User-Agent": "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36",
    "Accept": "application/json, text/plain, */*",
    "Accept-Language": "en-US,en;q=0.9",
}

TEAM_NAME_TO_ABBR: dict[str, str] = {
    "Atlanta Hawks": "ATL",
    "Boston Celtics": "BOS",
    "Brooklyn Nets": "BKN",
    "Charlotte Hornets": "CHA",
    "Chicago Bulls": "CHI",
    "Cleveland Cavaliers": "CLE",
    "Dallas Mavericks": "DAL",
    "Denver Nuggets": "DEN",
    "Detroit Pistons": "DET",
    "Golden State Warriors": "GSW",
    "Houston Rockets": "HOU",
    "Indiana Pacers": "IND",
    "LA Clippers": "LAC",
    "Los Angeles Clippers": "LAC",
    "Los Angeles Lakers": "LAL",
    "LA Lakers": "LAL",
    "Memphis Grizzlies": "MEM",
    "Miami Heat": "MIA",
    "Milwaukee Bucks": "MIL",
    "Minnesota Timberwolves": "MIN",
    "New Orleans Pelicans": "NOP",
    "New York Knicks": "NYK",
    "Oklahoma City Thunder": "OKC",
    "Orlando Magic": "ORL",
    "Philadelphia 76ers": "PHI",
    "Phoenix Suns": "PHX",
    "Portland Trail Blazers": "POR",
    "Sacramento Kings": "SAC",
    "San Antonio Spurs": "SAS",
    "Toronto Raptors": "TOR",
    "Utah Jazz": "UTA",
    "Washington Wizards": "WAS",
}

ESPN_ABBR_TO_NBA: dict[str, str] = {
    "GS": "GSW",
    "NO": "NOP",
    "NY": "NYK",
    "SA": "SAS",
    "UTAH": "UTA",
    "WSH": "WAS",
    "PHO": "PHX",
    "BRK": "BKN",
}


def _str_or_none(value: Any) -> str | None:
    if value is None:
        return None
    text = str(value).strip()
    return text if text else None


def _resolve_team_abbr(team_display_name: str, athlete_team: dict[str, Any] | None) -> str:
    abbr = TEAM_NAME_TO_ABBR.get(team_display_name.strip())
    if abbr:
        return abbr
    raw_abbr = str((athlete_team or {}).get("abbreviation") or "").strip().upper()
    if not raw_abbr:
        return ""
    return ESPN_ABBR_TO_NBA.get(raw_abbr, raw_abbr)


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


def normalize_injuries(payload: dict[str, Any], team_filter: tuple[str, ...]) -> list[dict[str, Any]]:
    """Normalize ESPN injuries JSON payload into flat player injury records."""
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


def fetch_injuries(
    config: ScraperConfig,
    requester: RateLimitedRequester,
    manifest: ExportManifest,
) -> list[dict[str, Any]]:
    """Export current NBA injury reports to `injuries.json`."""
    logger.info("Fetching current NBA injury reports from ESPN...")

    def _call() -> dict[str, Any]:
        direct_detail: str | None = None
        resp: requests.Response | None = None
        try:
            resp = requests.get(
                ESPN_INJURIES_URL,
                headers=ESPN_HEADERS,
                timeout=config.timeout_seconds,
            )
            if resp.status_code in (403, 429):
                direct_detail = f"HTTP {resp.status_code}"
        except requests.exceptions.RequestException as exc:
            direct_detail = type(exc).__name__
            if not config.nba_proxy:
                raise

        if direct_detail is not None:
            if not config.nba_proxy:
                status = resp.status_code if resp is not None else 403
                raise ScraperFatalError(
                    "DIRECT_BLOCKED_NO_PROXY",
                    f"Direct ESPN injuries request returned HTTP {status} and no fallback proxy is configured.",
                )
            logger.warning(
                "Direct ESPN injuries request failed (%s); retrying via configured proxy...",
                direct_detail,
            )
            try:
                resp = requests.get(
                    ESPN_INJURIES_URL,
                    headers=ESPN_HEADERS,
                    proxies={"http": config.nba_proxy, "https": config.nba_proxy},
                    timeout=(min(8, config.timeout_seconds), config.timeout_seconds),
                )
            except (
                requests.exceptions.ProxyError,
                requests.exceptions.ConnectTimeout,
                requests.exceptions.ConnectionError,
                requests.exceptions.Timeout,
            ) as exc:
                raise ScraperFatalError(
                    "PROXY_UNREACHABLE",
                    f"Direct ESPN injuries call failed ({direct_detail}) and fallback proxy was unreachable ({type(exc).__name__}).",
                ) from exc
            if resp.status_code in (403, 429):
                raise ScraperFatalError(
                    "UPSTREAM_BLOCKED",
                    f"ESPN blocked both direct ({direct_detail}) and proxy injuries requests with HTTP {resp.status_code}.",
                )

        assert resp is not None
        resp.raise_for_status()
        return resp.json()

    payload = requester.execute("ESPN.NBA.Injuries", _call)
    injuries = normalize_injuries(payload, config.teams)

    out_path = config.output_dir / "injuries.json"
    digest, size = write_json_atomic(
        out_path,
        {
            "season": config.season,
            "fetched_utc": _str_or_none(payload.get("timestamp")),
            "injuries": injuries,
        },
    )
    manifest.record_file("injuries", out_path, len(injuries), digest, size)
    logger.info("Wrote %d injury report entries to %s", len(injuries), out_path)
    return injuries
