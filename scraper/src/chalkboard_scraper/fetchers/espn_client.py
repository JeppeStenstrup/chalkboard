"""Shared ESPN public API client, team mapping, shot-zone classifier, and summary cache."""

from __future__ import annotations

import json
import logging
import math
from pathlib import Path
from typing import Any

from nba_api.stats.static import teams as nba_static_teams
import requests

from ..config import ScraperConfig
from ..http_client import RateLimitedRequester
from ..storage import write_json_atomic

logger = logging.getLogger(__name__)

ESPN_NBA_BASE = "https://site.api.espn.com/apis/site/v2/sports/basketball/nba"
ESPN_HEADERS = {
    "User-Agent": (
        "Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 "
        "(KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36"
    ),
    "Accept": "application/json",
}

# ESPN uses shorter abbreviations for 6 NBA teams; map to canonical NBA 3-letter codes.
ESPN_ABBR_TO_NBA: dict[str, str] = {
    "GS": "GSW",
    "NO": "NOP",
    "NY": "NYK",
    "SA": "SAS",
    "UTAH": "UTA",
    "WSH": "WAS",
}

_NBA_TEAMS_BY_ABBR: dict[str, dict[str, Any]] = {
    str(t["abbreviation"]).upper(): t for t in nba_static_teams.get_teams()
}


def normalize_espn_abbr(espn_abbr: str | None) -> str:
    raw = (espn_abbr or "").strip().upper()
    return ESPN_ABBR_TO_NBA.get(raw, raw)


def canonical_team_id(espn_abbr: str | None) -> int | None:
    abbr = normalize_espn_abbr(espn_abbr)
    team = _NBA_TEAMS_BY_ABBR.get(abbr)
    return int(team["id"]) if team else None


def season_to_espn_year(season: str) -> int:
    """Convert '2025-26' -> 2026 (ESPN uses the ending calendar year of the NBA season)."""
    text = (season or "").strip()
    if "-" in text:
        parts = text.split("-", 1)
        try:
            start_yr = int(parts[0])
            return start_yr + 1
        except ValueError:
            pass
    try:
        return int(text)
    except ValueError:
        return 2026


def espn_season_type_id(season_type: str) -> int:
    low = (season_type or "").strip().lower()
    if "playoff" in low:
        return 3
    if "pre" in low:
        return 1
    return 2  # Regular Season


def espn_get_json(
    url: str,
    timeout: int,
    requester: RateLimitedRequester,
    label: str,
) -> dict[str, Any]:
    def _fetch() -> dict[str, Any]:
        resp = requests.get(url, headers=ESPN_HEADERS, timeout=timeout)
        resp.raise_for_status()
        return resp.json()

    return requester.execute(label, _fetch)


def fetch_espn_team_directory(
    config: ScraperConfig,
    requester: RateLimitedRequester,
) -> list[dict[str, Any]]:
    """Return list of {espn_id, nba_team_id, abbreviation, display_name} for all 30 NBA teams."""
    cache_path = config.output_dir / ".espn_teams.json"
    if cache_path.exists():
        try:
            cached = json.loads(cache_path.read_text(encoding="utf-8"))
            if isinstance(cached, list) and len(cached) >= 30:
                return cached
        except Exception:
            pass

    payload = espn_get_json(
        f"{ESPN_NBA_BASE}/teams?limit=40",
        config.timeout_seconds,
        requester,
        "ESPN.NBA.Teams",
    )
    entries: list[dict[str, Any]] = []
    for sport in payload.get("sports") or []:
        for league in sport.get("leagues") or []:
            for wrapper in league.get("teams") or []:
                team = wrapper.get("team") or {}
                espn_id = str(team.get("id") or "").strip()
                abbr = normalize_espn_abbr(team.get("abbreviation"))
                nba_id = canonical_team_id(abbr)
                if not espn_id or not nba_id:
                    continue
                entries.append(
                    {
                        "espn_id": espn_id,
                        "nba_team_id": nba_id,
                        "abbreviation": abbr,
                        "display_name": str(team.get("displayName") or abbr),
                    }
                )

    entries.sort(key=lambda e: e["abbreviation"])
    if entries:
        write_json_atomic(cache_path, entries)
    return entries


def get_or_fetch_game_summary(
    game_id: str,
    config: ScraperConfig,
    requester: RateLimitedRequester,
    is_final: bool = True,
) -> dict[str, Any] | None:
    """Load cached ESPN game summary for completed games, or fetch & cache from ESPN."""
    cache_dir = config.output_dir / ".espn_summaries"
    cache_path = cache_dir / f"{game_id}.json"

    if is_final and cache_path.exists():
        try:
            return json.loads(cache_path.read_text(encoding="utf-8"))
        except Exception:
            pass

    try:
        summary = espn_get_json(
            f"{ESPN_NBA_BASE}/summary?event={game_id}",
            config.timeout_seconds,
            requester,
            f"ESPN.NBA.Summary({game_id})",
        )
    except Exception as exc:
        logger.warning("Failed to fetch ESPN summary for game %s: %s", game_id, exc)
        return None

    # Cache completed games on disk so subsequent runs and downstream jobs avoid redundant calls.
    status_completed = False
    try:
        comp = (summary.get("header") or {}).get("competitions", [{}])[0]
        status_completed = bool((comp.get("status") or {}).get("type", {}).get("completed"))
    except Exception:
        status_completed = is_final

    if is_final or status_completed:
        write_json_atomic(cache_path, summary)

    return summary


def load_cached_schedule_games(config: ScraperConfig) -> list[dict[str, Any]]:
    """Read completed games saved by fetch_schedule in `.espn_games_index.json`."""
    idx_path = config.output_dir / ".espn_games_index.json"
    if not idx_path.exists():
        return []
    try:
        data = json.loads(idx_path.read_text(encoding="utf-8"))
        return data if isinstance(data, list) else []
    except Exception:
        return []


def espn_coord_to_nba_loc(coord: dict[str, Any] | None) -> tuple[int, int] | None:
    """Convert ESPN (x, y) feet coordinates to NBA ShotChartDetail (loc_x, loc_y) tenths of a foot."""
    if not isinstance(coord, dict):
        return None
    x = coord.get("x")
    y = coord.get("y")
    if x is None or y is None:
        return None
    try:
        xf = float(x)
        yf = float(y)
    except (TypeError, ValueError):
        return None
    # ESPN uses huge negative sentinels (e.g. -214748340) for free throws / unlocated plays.
    if xf < -5.0 or xf > 55.0 or yf < -10.0 or yf > 95.0:
        return None
    loc_x = int(round((xf - 25.0) * 10.0))
    loc_y = int(round(yf * 10.0))
    return loc_x, loc_y


def classify_nba_shot_zone(loc_x: int, loc_y: int, is_three: bool) -> tuple[str, str, str, int]:
    """Return (shot_zone_basic, shot_zone_area, shot_zone_range, distance_ft) matching NBA conventions."""
    dist_ft = int(round(math.hypot(loc_x, loc_y) / 10.0))

    if loc_y >= 420 or dist_ft >= 42:
        zone_basic = "Backcourt"
    elif is_three:
        if loc_y <= 92 and loc_x <= -210:
            zone_basic = "Left Corner 3"
        elif loc_y <= 92 and loc_x >= 210:
            zone_basic = "Right Corner 3"
        else:
            zone_basic = "Above the Break 3"
    else:
        if dist_ft <= 4:
            zone_basic = "Restricted Area"
        elif -80 <= loc_x <= 80 and -50 <= loc_y <= 145:
            zone_basic = "In The Paint (Non-RA)"
        else:
            zone_basic = "Mid-Range"

    if zone_basic == "Backcourt":
        zone_area = "Back Court(BC)"
    elif abs(loc_x) <= 75:
        zone_area = "Center(C)"
    elif loc_x < -190:
        zone_area = "Left Side(L)"
    elif loc_x > 190:
        zone_area = "Right Side(R)"
    elif loc_x < 0:
        zone_area = "Left Side Center(LC)"
    else:
        zone_area = "Right Side Center(RC)"

    if dist_ft < 8:
        zone_range = "Less Than 8 ft."
    elif dist_ft < 16:
        zone_range = "8-16 ft."
    elif dist_ft < 24:
        zone_range = "16-24 ft."
    elif dist_ft < 42:
        zone_range = "24+ ft."
    else:
        zone_range = "Back Court Shot"

    return zone_basic, zone_area, zone_range, dist_ft


def format_iso_clock(display_clock: str | None) -> tuple[str, float | None]:
    """Convert ESPN display clock '11:41' or '32.4' to NBA ISO 'PT11M41.00S' and seconds remaining."""
    raw = (display_clock or "").strip()
    if not raw:
        return "", None
    try:
        if ":" in raw:
            mins_s, secs_s = raw.split(":", 1)
            mins = int(mins_s)
            secs = float(secs_s)
        else:
            mins = 0
            secs = float(raw)
        total = mins * 60.0 + secs
        return f"PT{mins:02d}M{secs:05.2f}S", total
    except ValueError:
        return raw, None
