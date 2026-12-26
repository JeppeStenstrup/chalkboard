"""Fetch NHL teams (standings) and active rosters via api-web.nhle.com."""

from __future__ import annotations

import logging
import os
from pathlib import Path
from typing import Any

import requests

from ...config import ScraperConfig
from ...http_client import RateLimitedRequester
from ...storage import ExportManifest, write_json_atomic

logger = logging.getLogger(__name__)

NHL_WEB_BASE = "https://api-web.nhle.com/v1"
NHL_HEADERS = {
    "User-Agent": "Mozilla/5.0 (X11; Linux x86_64) ChalkboardScraper/1.0",
    "Referer": "https://www.nhl.com/",
}


def nhl_season_id(season: str) -> str:
    """Convert '2026-27' -> '20262027' (or pass through an 8-digit season ID)."""
    clean = season.strip()
    if len(clean) == 8 and clean.isdigit():
        return clean
    if "-" in clean:
        parts = clean.split("-")
        start = int(parts[0])
        return f"{start}{start + 1}"
    return clean


def _localized(val: Any) -> str:
    if isinstance(val, dict):
        return str(val.get("default") or "")
    return str(val or "")


def _int(val: Any, default: int = 0) -> int:
    if val is None or val == "":
        return default
    try:
        return int(float(val))
    except (ValueError, TypeError):
        return default


def _float_or_none(val: Any) -> float | None:
    if val is None or val == "":
        return None
    try:
        return float(val)
    except (ValueError, TypeError):
        return None


def fetch_nhl_teams_and_players(
    config: ScraperConfig,
    requester: RateLimitedRequester,
    manifest: ExportManifest,
) -> tuple[list[dict[str, Any]], list[dict[str, Any]]]:
    """Export `teams.json` (with standings) and `players.json` (active rosters)."""
    session = requests.Session()
    session.headers.update(NHL_HEADERS)

    logger.info("Fetching NHL standings & teams...")
    standings_payload = requester.execute(
        "NHL.Standings",
        lambda: _get_json(session, f"{NHL_WEB_BASE}/standings/now", config.timeout_seconds),
    )

    wanted = {t.upper() for t in config.teams}
    teams: list[dict[str, Any]] = []
    for idx, row in enumerate(standings_payload.get("standings", []), start=1):
        abbr = _localized(row.get("teamAbbrev")).upper()
        if not abbr:
            continue
        if wanted and abbr not in wanted:
            continue

        teams.append(
            {
                "abbreviation": abbr,
                "full_name": _localized(row.get("teamName")),
                "nickname": _localized(row.get("teamCommonName")),
                "city": _localized(row.get("placeName")),
                "conference": str(row.get("conferenceName") or ""),
                "division": str(row.get("divisionName") or ""),
                "games_played": _int(row.get("gamesPlayed")),
                "wins": _int(row.get("wins")),
                "losses": _int(row.get("losses")),
                "ot_losses": _int(row.get("otLosses")),
                "points": _int(row.get("points")),
                "point_pct": _float_or_none(row.get("pointPctg")),
                "home_wins": _int(row.get("homeWins")),
                "home_losses": _int(row.get("homeLosses")),
                "home_ot_losses": _int(row.get("homeOtLosses")),
                "away_wins": _int(row.get("roadWins")),
                "away_losses": _int(row.get("roadLosses")),
                "away_ot_losses": _int(row.get("roadOtLosses")),
                "goals_for": _int(row.get("goalFor")),
                "goals_against": _int(row.get("goalAgainst")),
                "goal_diff": _int(row.get("goalDifferential")),
                "l10_wins": _int(row.get("l10Wins")),
                "l10_losses": _int(row.get("l10Losses")),
                "l10_ot_losses": _int(row.get("l10OtLosses")),
                "streak_code": str(row.get("streakCode") or ""),
                "streak_count": _int(row.get("streakCount")),
                "conference_rank": _int(row.get("conferenceSequence"), idx),
                "division_rank": _int(row.get("divisionSequence"), idx),
                "logo_url": str(row.get("teamLogo") or "") or f"https://assets.nhle.com/logos/nhl/svg/{abbr}_light.svg",
                "logo_dark_url": str(row.get("teamLogoDark") or "") or f"https://assets.nhle.com/logos/nhl/svg/{abbr}_dark.svg",
            }
        )

    teams.sort(key=lambda t: t["abbreviation"])
    teams_path = config.output_dir / "teams.json"
    digest, size = write_json_atomic(
        teams_path,
        {"season": config.season, "teams": teams},
    )
    manifest.record_file("teams", teams_path, len(teams), digest, size)
    logger.info("Wrote %d NHL teams to %s", len(teams), teams_path)

    _sync_nhl_team_logos(session, teams, config)

    # Fetch active roster for each team
    players_by_id: dict[int, dict[str, Any]] = {}
    for team in teams:
        abbr = team["abbreviation"]
        try:
            roster = requester.execute(
                f"NHL.Roster({abbr})",
                lambda a=abbr: _get_json(
                    session, f"{NHL_WEB_BASE}/roster/{a}/current", config.timeout_seconds
                ),
            )
        except Exception:
            logger.warning("Failed to fetch roster for %s; skipping.", abbr)
            continue

        for group in ("forwards", "defensemen", "goalies"):
            for p in roster.get(group, []) or []:
                pid = _int(p.get("id"))
                if pid <= 0:
                    continue
                first = _localized(p.get("firstName"))
                last = _localized(p.get("lastName"))
                players_by_id[pid] = {
                    "player_id": pid,
                    "full_name": f"{first} {last}".strip(),
                    "team_abbreviation": abbr,
                    "position": str(p.get("positionCode") or ""),
                    "sweater_number": _int(p.get("sweaterNumber")) or None,
                    "shoots_catches": str(p.get("shootsCatches") or "") or None,
                    "height_in": _int(p.get("heightInInches")) or None,
                    "weight_lb": _int(p.get("weightInPounds")) or None,
                    "birth_country": str(p.get("birthCountry") or "") or None,
                    "headshot_url": str(p.get("headshot") or "") or None,
                }

    players = sorted(players_by_id.values(), key=lambda p: p["player_id"])
    players_path = config.output_dir / "players.json"
    p_digest, p_size = write_json_atomic(
        players_path,
        {"season": config.season, "players": players},
    )
    manifest.record_file("players", players_path, len(players), p_digest, p_size)
    logger.info("Wrote %d NHL players to %s", len(players), players_path)

    return teams, players


def _get_json(session: requests.Session, url: str, timeout: int) -> dict[str, Any]:
    resp = session.get(url, timeout=timeout)
    resp.raise_for_status()
    return resp.json()


def _sync_nhl_team_logos(
    session: requests.Session,
    teams: list[dict[str, Any]],
    config: ScraperConfig,
) -> None:
    """Download NHL light & dark team SVG logos into `<data_dir>/logos/{ABBR}_{light|dark}.svg`."""
    logos_dir = config.resolved_logos_dir()
    logos_dir.mkdir(parents=True, exist_ok=True)
    downloaded = 0

    for team in teams:
        abbr = str(team.get("abbreviation") or "").strip().upper()
        if not abbr:
            continue
        for variant, key in (("light", "logo_url"), ("dark", "logo_dark_url")):
            url = str(team.get(key) or "").strip()
            if not url:
                continue
            dest = logos_dir / f"{abbr}_{variant}.svg"
            if dest.exists() and dest.stat().st_size > 0:
                continue
            if _download_svg_atomic(session, url, dest, config.timeout_seconds):
                downloaded += 1

    if downloaded:
        logger.info("Downloaded %d NHL team SVG logos into %s", downloaded, logos_dir)


def _download_svg_atomic(
    session: requests.Session,
    url: str,
    dest: Path,
    timeout: int,
) -> bool:
    try:
        resp = session.get(url, timeout=timeout)
        resp.raise_for_status()
        content = resp.content
        if not content or len(content) > 512_000 or b"<svg" not in content.lower():
            logger.warning("Skipping non-SVG NHL logo response from %s", url)
            return False
        tmp = dest.with_suffix(".svg.tmp")
        tmp.write_bytes(content)
        os.replace(tmp, dest)
        return True
    except Exception as exc:
        logger.warning("Failed to download NHL logo %s -> %s: %s", url, dest.name, exc)
        return False
