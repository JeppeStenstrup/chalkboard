"""Fetch official @NHL YouTube full-game highlight links via public RSS & playlist feeds."""

from __future__ import annotations

from datetime import datetime
import json
import logging
import re
from typing import Any
import xml.etree.ElementTree as ET

import requests

from ...config import ScraperConfig
from ...http_client import RateLimitedRequester
from ...storage import ExportManifest, write_json_atomic
from .teams import NHL_HEADERS, NHL_WEB_BASE, _int, nhl_season_id

logger = logging.getLogger(__name__)

NHL_CHANNEL_ID = "UCqFMzb-4AUf6WAIbl132QKA"

YOUTUBE_HEADERS: dict[str, str] = {
    "User-Agent": "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36",
    "Accept-Language": "en-US,en;q=0.9",
    "Cookie": "SOCS=CAI",
}

ATOM_NS = {
    "atom": "http://www.w3.org/2005/Atom",
    "yt": "http://www.youtube.com/xml/schemas/2015",
}

NHL_NICKNAME_TO_ABBR: dict[str, str] = {
    "DUCKS": "ANA",
    "ANAHEIM DUCKS": "ANA",
    "BRUINS": "BOS",
    "BOSTON BRUINS": "BOS",
    "SABRES": "BUF",
    "BUFFALO SABRES": "BUF",
    "FLAMES": "CGY",
    "CALGARY FLAMES": "CGY",
    "HURRICANES": "CAR",
    "CAROLINA HURRICANES": "CAR",
    "BLACKHAWKS": "CHI",
    "CHICAGO BLACKHAWKS": "CHI",
    "AVALANCHE": "COL",
    "COLORADO AVALANCHE": "COL",
    "BLUE JACKETS": "CBJ",
    "COLUMBUS BLUE JACKETS": "CBJ",
    "STARS": "DAL",
    "DALLAS STARS": "DAL",
    "RED WINGS": "DET",
    "DETROIT RED WINGS": "DET",
    "OILERS": "EDM",
    "EDMONTON OILERS": "EDM",
    "PANTHERS": "FLA",
    "FLORIDA PANTHERS": "FLA",
    "KINGS": "LAK",
    "LOS ANGELES KINGS": "LAK",
    "WILD": "MIN",
    "MINNESOTA WILD": "MIN",
    "CANADIENS": "MTL",
    "MONTREAL CANADIENS": "MTL",
    "PREDATORS": "NSH",
    "NASHVILLE PREDATORS": "NSH",
    "DEVILS": "NJD",
    "NEW JERSEY DEVILS": "NJD",
    "ISLANDERS": "NYI",
    "NEW YORK ISLANDERS": "NYI",
    "RANGERS": "NYR",
    "NEW YORK RANGERS": "NYR",
    "SENATORS": "OTT",
    "OTTAWA SENATORS": "OTT",
    "FLYERS": "PHI",
    "PHILADELPHIA FLYERS": "PHI",
    "PENGUINS": "PIT",
    "PITTSBURGH PENGUINS": "PIT",
    "SHARKS": "SJS",
    "SAN JOSE SHARKS": "SJS",
    "KRAKEN": "SEA",
    "SEATTLE KRAKEN": "SEA",
    "BLUES": "STL",
    "ST. LOUIS BLUES": "STL",
    "ST LOUIS BLUES": "STL",
    "LIGHTNING": "TBL",
    "TAMPA BAY LIGHTNING": "TBL",
    "MAPLE LEAFS": "TOR",
    "TORONTO MAPLE LEAFS": "TOR",
    "UTAH": "UTA",
    "UTAH HOCKEY CLUB": "UTA",
    "MAMMOTH": "UTA",
    "UTAH MAMMOTH": "UTA",
    "CANUCKS": "VAN",
    "VANCOUVER CANUCKS": "VAN",
    "GOLDEN KNIGHTS": "VGK",
    "VEGAS GOLDEN KNIGHTS": "VGK",
    "CAPITALS": "WSH",
    "WASHINGTON CAPITALS": "WSH",
    "JETS": "WPG",
    "WINNIPEG JETS": "WPG",
}

_MATCHUP_RE = re.compile(
    r"^(?:EXTENDED:\s*)?(?P<away>[A-Za-z0-9.\s']+?)\s+(?:vs\.?|at)\s+(?P<home>[A-Za-z0-9.\s']+?)$",
    re.IGNORECASE,
)

_DATE_RE = re.compile(
    r"(?P<month>January|February|March|April|May|June|July|August|September|October|November|December|Jan|Feb|Mar|Apr|Jun|Jul|Aug|Sep|Oct|Nov|Dec)\.?\s+(?P<day>\d{1,2}),?\s+(?P<year>\d{4})",
    re.IGNORECASE,
)


def _fetch_text(url: str, config: ScraperConfig) -> str:
    resp = requests.get(url, headers=YOUTUBE_HEADERS, timeout=config.timeout_seconds)
    resp.raise_for_status()
    return resp.text


def _discover_nhl_highlight_playlists(
    config: ScraperConfig,
    requester: RateLimitedRequester,
) -> list[str]:
    url = "https://www.youtube.com/@NHL/playlists"
    try:
        html = requester.execute(
            "YouTube.NHL.Playlists",
            lambda: _fetch_text(url, config),
        )
        m = re.search(r"var ytInitialData = (\{.*?\});</script>", html)
        if not m:
            return []

        data = json.loads(m.group(1))
        found: list[str] = []

        def walk(obj: Any) -> None:
            if isinstance(obj, dict):
                if "lockupViewModel" in obj:
                    vm = obj["lockupViewModel"]
                    title = (
                        vm.get("metadata", {})
                        .get("lockupMetadataViewModel", {})
                        .get("title", {})
                        .get("content", "")
                    )
                    if "HIGHLIGHT" in title.upper():
                        for pid in re.findall(r"PL[A-Za-z0-9_-]{10,40}", json.dumps(vm)):
                            if not pid.startswith("PLAYLIST_"):
                                found.append(pid)
                for v in obj.values():
                    walk(v)
            elif isinstance(obj, list):
                for v in obj:
                    walk(v)

        walk(data)
        return list(dict.fromkeys(found))[:6]
    except Exception as exc:
        logger.warning("NHL playlist discovery failed (%s); using channel RSS.", exc)
        return []


def _fetch_rss_entries(
    url: str,
    label: str,
    config: ScraperConfig,
    requester: RateLimitedRequester,
) -> list[tuple[str, str, str | None]]:
    xml_text = requester.execute(label, lambda: _fetch_text(url, config))
    root = ET.fromstring(xml_text)
    entries: list[tuple[str, str, str | None]] = []
    for entry in root.findall("atom:entry", ATOM_NS):
        vid_el = entry.find("yt:videoId", ATOM_NS)
        title_el = entry.find("atom:title", ATOM_NS)
        pub_el = entry.find("atom:published", ATOM_NS)
        if vid_el is None or title_el is None or not vid_el.text or not title_el.text:
            continue
        entries.append(
            (
                vid_el.text.strip(),
                title_el.text.strip(),
                pub_el.text.strip() if pub_el is not None and pub_el.text else None,
            )
        )
    return entries


def parse_nhl_highlight_title(title: str, published_utc: str | None = None) -> dict[str, Any] | None:
    """Parse an official @NHL highlight title into matchup + date metadata."""
    upper = title.upper()
    if "HIGHLIGHT" not in upper:
        return None
    if "PRESEASON" in upper:
        return None

    parts = [p.strip() for p in title.split("|") if p.strip()]
    if not parts:
        return None

    matchup_match = _MATCHUP_RE.match(parts[0])
    if not matchup_match:
        return None

    away_name = " ".join(matchup_match.group("away").upper().split())
    home_name = " ".join(matchup_match.group("home").upper().split())
    away_abbr = NHL_NICKNAME_TO_ABBR.get(away_name)
    home_abbr = NHL_NICKNAME_TO_ABBR.get(home_name)
    if not away_abbr or not home_abbr:
        return None

    game_date: str | None = None
    date_match = _DATE_RE.search(title)
    if date_match:
        month_str = date_match.group("month").rstrip(".")
        for fmt in ("%B %d %Y", "%b %d %Y"):
            try:
                dt = datetime.strptime(f"{month_str} {date_match.group('day')} {date_match.group('year')}", fmt)
                game_date = dt.strftime("%Y-%m-%d")
                break
            except ValueError:
                continue

    if not game_date and published_utc:
        game_date = published_utc[:10]

    if not game_date:
        return None

    return {
        "away_team_abbreviation": away_abbr,
        "home_team_abbreviation": home_abbr,
        "game_date": game_date,
        "is_extended": "EXTENDED" in upper,
    }


def _load_existing_highlights(out_path: Any) -> dict[tuple[str, str, str], dict[str, Any]]:
    if not out_path.exists():
        return {}
    try:
        payload = json.loads(out_path.read_text(encoding="utf-8"))
        existing: dict[tuple[str, str, str], dict[str, Any]] = {}
        for item in payload.get("highlights", []) or []:
            key = (
                str(item.get("game_date") or ""),
                str(item.get("away_team_abbreviation") or "").upper(),
                str(item.get("home_team_abbreviation") or "").upper(),
            )
            if all(key):
                existing[key] = item
        return existing
    except Exception:
        return {}


def _resolve_team_abbreviations(config: ScraperConfig) -> list[str]:
    if config.teams:
        return sorted({t.upper() for t in config.teams})
    teams_path = config.output_dir / "teams.json"
    if teams_path.exists():
        try:
            payload = json.loads(teams_path.read_text(encoding="utf-8"))
            abbrs = sorted({str(t.get("abbreviation") or "").upper() for t in payload.get("teams", []) or [] if t.get("abbreviation")})
            if abbrs:
                return abbrs
        except Exception:
            pass
    return sorted(set(NHL_NICKNAME_TO_ABBR.values()))


def fetch_nhl_highlights(
    config: ScraperConfig,
    requester: RateLimitedRequester,
    manifest: ExportManifest,
) -> list[dict[str, Any]]:
    """Export official NHL game recap/condensed video links to `highlights.json`."""
    logger.info("Fetching official NHL game recap & condensed game highlights...")
    out_path = config.output_dir / "highlights.json"
    merged = _load_existing_highlights(out_path)
    wanted = {abbr.upper() for abbr in config.teams}

    session = requests.Session()
    session.headers.update(NHL_HEADERS)
    season_id = nhl_season_id(config.season)

    team_abbrs = _resolve_team_abbreviations(config)
    if config.max_games is not None and 0 < config.max_games < 10 and not config.teams:
        team_abbrs = team_abbrs[: min(len(team_abbrs), max(4, config.max_games))]

    for abbr in team_abbrs:
        try:
            payload = requester.execute(
                f"NHL.HighlightsSchedule({abbr}, {season_id})",
                lambda a=abbr: session.get(
                    f"{NHL_WEB_BASE}/club-schedule-season/{a}/{season_id}",
                    timeout=config.timeout_seconds,
                ).json(),
            )
        except Exception as exc:
            logger.warning("Failed fetching NHL schedule recaps for %s (%s); continuing.", abbr, exc)
            continue

        for g in payload.get("games", []) or []:
            if _int(g.get("gameType")) not in (2, 3):
                continue
            if str(g.get("gameState") or "").upper() not in ("OFF", "FINAL"):
                continue

            condensed = g.get("condensedGame")
            recap = g.get("threeMinRecap")
            path = condensed if isinstance(condensed, str) and condensed.startswith("/") else (
                recap if isinstance(recap, str) and recap.startswith("/") else None
            )
            if not path:
                continue

            away_abbr = str((g.get("awayTeam") or {}).get("abbrev") or "").upper()
            home_abbr = str((g.get("homeTeam") or {}).get("abbrev") or "").upper()
            game_date = str(g.get("gameDate") or "")[:10]
            if not away_abbr or not home_abbr or not game_date:
                continue
            if wanted and away_abbr not in wanted and home_abbr not in wanted:
                continue

            is_extended = isinstance(condensed, str) and condensed.startswith("/")
            key = (game_date, away_abbr, home_abbr)
            candidate = {
                "video_id": str(g.get("id") or path.rsplit("-", 1)[-1]),
                "url": f"https://www.nhl.com{path}",
                "title": f"{away_abbr} at {home_abbr} — {'Condensed Game' if is_extended else 'Game Recap'} ({game_date})",
                "away_team_abbreviation": away_abbr,
                "home_team_abbreviation": home_abbr,
                "game_date": game_date,
                "is_extended": is_extended,
                "published_utc": str(g.get("startTimeUTC") or "") or None,
            }

            existing = merged.get(key)
            if existing is None or (candidate["is_extended"] and not existing.get("is_extended")):
                merged[key] = candidate

    # Secondary best-effort fallback: @NHL YouTube RSS
    try:
        playlist_ids = _discover_nhl_highlight_playlists(config, requester)
        feed_sources: list[tuple[str, str]] = [
            (f"https://www.youtube.com/feeds/videos.xml?channel_id={NHL_CHANNEL_ID}", "YouTube.NHL.ChannelRSS"),
            *[
                (f"https://www.youtube.com/feeds/videos.xml?playlist_id={pid}", f"YouTube.NHL.PlaylistRSS.{pid}")
                for pid in playlist_ids
            ],
        ]
        for feed_url, label in feed_sources:
            try:
                entries = _fetch_rss_entries(feed_url, label, config, requester)
            except Exception as exc:
                logger.warning("Failed fetching %s (%s); continuing.", label, exc)
                continue

            for video_id, title, published_utc in entries:
                parsed = parse_nhl_highlight_title(title, published_utc)
                if parsed is None:
                    continue
                away_abbr = parsed["away_team_abbreviation"]
                home_abbr = parsed["home_team_abbreviation"]
                if wanted and away_abbr not in wanted and home_abbr not in wanted:
                    continue
                key = (parsed["game_date"], away_abbr, home_abbr)
                if key not in merged:
                    merged[key] = {
                        "video_id": video_id,
                        "url": f"https://www.youtube.com/watch?v={video_id}",
                        "title": title,
                        "away_team_abbreviation": away_abbr,
                        "home_team_abbreviation": home_abbr,
                        "game_date": parsed["game_date"],
                        "is_extended": parsed["is_extended"],
                        "published_utc": published_utc,
                    }
    except Exception as exc:
        logger.warning("YouTube NHL RSS fallback failed (%s); continuing.", exc)

    highlights = sorted(
        merged.values(),
        key=lambda r: (r["game_date"], r["away_team_abbreviation"], r["home_team_abbreviation"]),
        reverse=True,
    )

    digest, size = write_json_atomic(
        out_path,
        {
            "season": config.season,
            "channel_id": NHL_CHANNEL_ID,
            "highlights": highlights,
        },
    )
    manifest.record_file("nhl_highlights", out_path, len(highlights), digest, size)
    logger.info("Wrote %d official @NHL highlight video entries to %s", len(highlights), out_path)
    return highlights
