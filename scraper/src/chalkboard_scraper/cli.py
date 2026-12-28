"""CLI entrypoint for the Chalkboard NBA scraper."""

from __future__ import annotations

import argparse
import logging
from pathlib import Path
import sys

from .config import ALL_JOBS, NBA_DEFAULT_JOBS, NHL_JOBS, SUPPORTED_SPORTS, ScraperConfig
from .errors import FAILURE_MARKER_PREFIX, ScraperFatalError
from .runner import run_loop


def build_parser(defaults: ScraperConfig) -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        prog="chalkboard-scraper",
        description="Fetch NBA or NHL teams, schedules, stats, shot charts, and play-by-play logs into JSON.",
    )
    parser.add_argument(
        "--sport",
        choices=list(SUPPORTED_SPORTS),
        default=defaults.sport,
        help="Sport to scrape: nba or nhl (default: nba).",
    )
    parser.add_argument(
        "--jobs",
        nargs="+",
        choices=[*ALL_JOBS, "all"],
        default=["all"],
        help="Jobs to run (default: all).",
    )
    parser.add_argument(
        "--season",
        default=defaults.season,
        help=f"NBA season string, e.g. 2024-25 (default: {defaults.season}).",
    )
    parser.add_argument(
        "--season-type",
        default=defaults.season_type,
        help=f"Season type (default: '{defaults.season_type}').",
    )
    parser.add_argument(
        "--output-dir",
        type=Path,
        default=defaults.output_dir,
        help=f"Directory for exported JSON files (default: {defaults.output_dir}).",
    )
    parser.add_argument(
        "--teams",
        nargs="*",
        default=[],
        help="Optional list of team abbreviations to filter (e.g. DEN BOS GSW).",
    )
    parser.add_argument(
        "--max-games",
        type=int,
        default=defaults.max_games,
        help=f"Max recent games to fetch PBP for (default: {defaults.max_games}).",
    )
    parser.add_argument(
        "--include-player-playtypes",
        action="store_true",
        help="Also fetch player-level Synergy play-type stats (extra API calls).",
    )
    parser.add_argument(
        "--delay",
        type=float,
        default=defaults.request_delay_seconds,
        help=f"Minimum delay in seconds between API requests (default: {defaults.request_delay_seconds}).",
    )
    parser.add_argument(
        "--timeout",
        type=int,
        default=defaults.timeout_seconds,
        help=f"HTTP timeout in seconds per API call (default: {defaults.timeout_seconds}).",
    )
    parser.add_argument(
        "--max-retries",
        type=int,
        default=defaults.max_retries,
        help=f"Retries per failed API call (default: {defaults.max_retries}).",
    )
    parser.add_argument(
        "--interval-minutes",
        type=int,
        default=None,
        help="If set, run periodically every N minutes instead of exiting after one run.",
    )
    parser.add_argument(
        "--proxy",
        default=defaults.nba_proxy,
        help="Optional HTTP/SOCKS5 proxy URL used ONLY for stats.nba.com (e.g. socks5h://pi:1080). Env: CHALKBOARD_NBA_PROXY.",
    )
    parser.add_argument(
        "--log-level",
        default=defaults.log_level,
        choices=["DEBUG", "INFO", "WARNING", "ERROR"],
        help="Logging verbosity (default: INFO).",
    )
    return parser


def parse_config(argv: list[str] | None = None) -> ScraperConfig:
    defaults = ScraperConfig.from_env_defaults()
    args = build_parser(defaults).parse_args(argv)
    sport = args.sport.lower()
    default_jobs = NHL_JOBS if sport == "nhl" else NBA_DEFAULT_JOBS
    jobs = default_jobs if "all" in args.jobs else tuple(dict.fromkeys(args.jobs))
    return ScraperConfig(
        sport=sport,
        season=args.season,
        season_type=args.season_type,
        output_dir=args.output_dir,
        jobs=jobs,
        teams=tuple(t.upper() for t in args.teams),
        max_games=args.max_games,
        request_delay_seconds=args.delay,
        timeout_seconds=args.timeout,
        max_retries=args.max_retries,
        interval_minutes=args.interval_minutes,
        include_player_playtypes=args.include_player_playtypes,
        nba_proxy=(args.proxy or "").strip() or None,
        log_level=args.log_level,
    )


def main(argv: list[str] | None = None) -> int:
    config = parse_config(argv)
    logging.basicConfig(
        level=getattr(logging, config.log_level),
        format="%(asctime)s [%(levelname)s] %(name)s: %(message)s",
    )
    try:
        run_loop(config)
    except KeyboardInterrupt:
        logging.getLogger(__name__).info("Interrupted by user, exiting cleanly.")
        return 130
    except ScraperFatalError as exc:
        logging.getLogger(__name__).error("%s", exc.summary)
        print(exc.format_marker_line(), file=sys.stderr, flush=True)
        return 1
    except Exception as exc:
        logging.getLogger(__name__).exception("Unhandled scraper error: %s", exc)
        print(
            f"{FAILURE_MARKER_PREFIX} UNEXPECTED_ERROR | {type(exc).__name__}: {exc}",
            file=sys.stderr,
            flush=True,
        )
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
