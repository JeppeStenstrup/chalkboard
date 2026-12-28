"""Fetch official @NBA YouTube full-game highlight links via public RSS & playlist feeds."""

from __future__ import annotations

from datetime import datetime
import json
import logging
import re
from typing import Any
import xml.etree.ElementTree as ET

import requests

from ..config import ScraperConfig
from ..errors import ScraperFatalError
from ..http_client import RateLimitedRequester
from ..storage import ExportManifest, write_json_atomic

logger = logging.getLogger(__name__)

NBA_CHANNEL_ID = "UCWJ2lWNubArHWmf3FIHbfcQ"
DEFAULT_PLAYLIST_IDS: tuple[str, ...] = ("PLb1hR8isM71Y", "PLftRqjkDhxkg")

YOUTUBE_HEADERS: dict[str, str] = {
    "User-Agent": "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36",
    "Accept-Language": "en-US,en;q=0.9",
    "Cookie": "SOCS=CAI",
}

ATOM_NS = {
    "atom": "http://www.w3.org/2005/Atom",
    "yt": "http://www.youtube.com/xml/schemas/2015",
}

TEAM_NICKNAME_TO_ABBR: dict[str, str] = {
    "HAWKS": "ATL",
    "CELTICS": "BOS",
    "NETS": "BKN",
    "HORNETS": "CHA",
    "BULLS": "CHI",
    "CAVALIERS": "CLE",
    "CAVS": "CLE",
    "MAVERICKS": "DAL",
    "MAVS": "DAL",
    "NUGGETS": "DEN",
    "PISTONS": "DET",
    "WARRIORS": "GSW",
    "ROCKETS": "HOU",
    "PACERS": "IND",
    "CLIPPERS": "LAC",
    "LAKERS": "LAL",
    "GRIZZLIES": "MEM",
    "HEAT": "MIA",
    "BUCKS": "MIL",
    "TIMBERWOLVES": "MIN",
    "WOLVES": "MIN",
    "PELICANS": "NOP",
    "KNICKS": "NYK",
    "THUNDER": "OKC",
    "MAGIC": "ORL",
    "76ERS": "PHI",
    "SIXERS": "PHI",
    "SUNS": "PHX",
    "TRAIL BLAZERS": "POR",
    "BLAZERS": "POR",
    "KINGS": "SAC",
    "SPURS": "SAS",
    "RAPTORS": "TOR",
    "JAZZ": "UTA",
    "WIZARDS": "WAS",
}

_MATCHUP_RE = re.compile(
    r"^(?:EXTENDED:\s*)?(?:#\d+\s+)?(?P<away>[A-Z0-9\s]+?)\s+at\s+(?:#\d+\s+)?(?P<home>[A-Z0-9\s]+?)$",
    re.IGNORECASE,
)

_DATE_RE = re.compile(
    r"(?P<month>January|February|March|April|May|June|July|August|September|October|November|December)\s+(?P<day>\d{1,2}),\s+(?P<year>\d{4})",
    re.IGNORECASE,
)


def _fetch_text_with_optional_proxy(
    url: str,
    config: ScraperConfig,
) -> str:
    resp = requests.get(url, headers=YOUTUBE_HEADERS, timeout=config.timeout_seconds)
    if resp.status_code in (403, 429) and config.nba_proxy:
        logger.warning("Direct YouTube request returned HTTP %d; retrying via proxy...", resp.status_code)
        try:
            resp = requests.get(
                url,
                headers=YOUTUBE_HEADERS,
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
                f"Direct YouTube request returned HTTP {resp.status_code} and fallback proxy was unreachable ({type(exc).__name__}).",
            ) from exc
    resp.raise_for_status()
    return resp.text


def _discover_season_highlight_playlists(
    config: ScraperConfig,
    requester: RateLimitedRequester,
) -> list[str]:
    """Discover Extended + Nightly Full Game Highlights playlists on @NBA/playlists."""
    url = "https://www.youtube.com/@NBA/playlists"
    try:
        html = requester.execute(
            "YouTube.NBA.Playlists",
            lambda: _fetch_text_with_optional_proxy(url, config),
        )
        m = re.search(r"var ytInitialData = (\{.*?\});</script>", html)
        if not m:
            return list(DEFAULT_PLAYLIST_IDS)

        data = json.loads(m.group(1))
        season_extended: list[str] = []
        season_nightly: list[str] = []
        other_highlight: list[str] = []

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
                        pids = [
                            p for p in re.findall(r"PL[A-Za-z0-9_-]{10,40}", json.dumps(vm))
                            if not p.startswith("PLAYLIST_")
                        ]
                        for pid in pids:
                            if config.season in title and "EXTENDED" in title.upper():
                                season_extended.append(pid)
                            elif config.season in title and "FULL GAME" in title.upper():
                                season_nightly.append(pid)
                            elif "FULL GAME" in title.upper() or "EXTENDED" in title.upper():
                                other_highlight.append(pid)
                for v in obj.values():
                    walk(v)
            elif isinstance(obj, list):
                for v in obj:
                    walk(v)

        walk(data)
        discovered = list(dict.fromkeys([*season_extended, *season_nightly, *other_highlight, *DEFAULT_PLAYLIST_IDS]))
        return discovered
    except Exception as exc:
        logger.warning("Playlist discovery failed (%s); using default @NBA highlight playlists.", exc)
        return list(DEFAULT_PLAYLIST_IDS)


def _fetch_rss_entries(
    url: str,
    label: str,
    config: ScraperConfig,
    requester: RateLimitedRequester,
) -> list[tuple[str, str, str | None]]:
    xml_text = requester.execute(
        label,
        lambda: _fetch_text_with_optional_proxy(url, config),
    )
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


def parse_nba_highlight_title(title: str) -> dict[str, Any] | None:
    """Parse an official @NBA highlight title into matchup + date metadata."""
    upper = title.upper()
    if "HIGHLIGHTS" not in upper or "FULL GAME" not in upper:
        return None
    if "PRESEASON" in upper:
        return None

    parts = [p.strip() for p in title.split("|") if p.strip()]
    if len(parts) < 2:
        return None

    matchup_match = _MATCHUP_RE.match(parts[0])
    if not matchup_match:
        return None

    away_name = " ".join(matchup_match.group("away").upper().split())
    home_name = " ".join(matchup_match.group("home").upper().split())
    away_abbr = TEAM_NICKNAME_TO_ABBR.get(away_name)
    home_abbr = TEAM_NICKNAME_TO_ABBR.get(home_name)
    if not away_abbr or not home_abbr:
        return None

    date_match = _DATE_RE.search(parts[-1]) or _DATE_RE.search(title)
    if not date_match:
        return None

    try:
        parsed_dt = datetime.strptime(
            f"{date_match.group('month')} {date_match.group('day')}, {date_match.group('year')}",
            "%B %d, %Y",
        )
    except ValueError:
        return None

    return {
        "away_team_abbreviation": away_abbr,
        "home_team_abbreviation": home_abbr,
        "game_date": parsed_dt.strftime("%Y-%m-%d"),
        "is_extended": upper.lstrip().startswith("EXTENDED:"),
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


def fetch_highlights(
    config: ScraperConfig,
    requester: RateLimitedRequester,
    manifest: ExportManifest,
) -> list[dict[str, Any]]:
    """Export official @NBA YouTube full-game highlight links to `highlights.json`."""
    logger.info("Fetching official @NBA YouTube full-game highlights...")
    out_path = config.output_dir / "highlights.json"
    merged = _load_existing_highlights(out_path)
    wanted = {abbr.upper() for abbr in config.teams}

    playlist_ids = _discover_season_highlight_playlists(config, requester)
    feed_sources: list[tuple[str, str]] = [
        (f"https://www.youtube.com/feeds/videos.xml?channel_id={NBA_CHANNEL_ID}", "YouTube.NBA.ChannelRSS"),
        *[
            (f"https://www.youtube.com/feeds/videos.xml?playlist_id={pid}", f"YouTube.NBA.PlaylistRSS.{pid}")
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
            parsed = parse_nba_highlight_title(title)
            if parsed is None:
                continue

            away_abbr = parsed["away_team_abbreviation"]
            home_abbr = parsed["home_team_abbreviation"]
            if wanted and away_abbr not in wanted and home_abbr not in wanted:
                continue

            key = (parsed["game_date"], away_abbr, home_abbr)
            candidate = {
                "video_id": video_id,
                "url": f"https://www.youtube.com/watch?v={video_id}",
                "title": title,
                "away_team_abbreviation": away_abbr,
                "home_team_abbreviation": home_abbr,
                "game_date": parsed["game_date"],
                "is_extended": parsed["is_extended"],
                "published_utc": published_utc,
            }

            existing = merged.get(key)
            if existing is None or (candidate["is_extended"] and not existing.get("is_extended")):
                merged[key] = candidate

    highlights = sorted(
        merged.values(),
        key=lambda r: (r["game_date"], r["away_team_abbreviation"], r["home_team_abbreviation"]),
        reverse=True,
    )

    digest, size = write_json_atomic(
        out_path,
        {
            "season": config.season,
            "channel_id": NBA_CHANNEL_ID,
            "highlights": highlights,
        },
    )
    manifest.record_file("highlights", out_path, len(highlights), digest, size)
    logger.info("Wrote %d official @NBA highlight video entries to %s", len(highlights), out_path)
    return highlights
