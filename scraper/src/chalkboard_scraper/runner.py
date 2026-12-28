"""Orchestrates scraper jobs, state persistence, manifest updates, and periodic runs."""

from __future__ import annotations

import logging
import time

from .config import ScraperConfig
from .errors import ScraperFatalError
from .fetchers import (
    fetch_games_and_pbp,
    fetch_highlights,
    fetch_injuries,
    fetch_passing_stats,
    fetch_player_stats,
    fetch_playtypes,
    fetch_schedule,
    fetch_shots,
    fetch_team_dna_stats,
    fetch_teams_and_players,
)
from .fetchers.nhl import (
    fetch_nhl_game_logs,
    fetch_nhl_highlights,
    fetch_nhl_injuries,
    fetch_nhl_pbp_and_replays,
    fetch_nhl_player_stats,
    fetch_nhl_schedule_and_games,
    fetch_nhl_team_stats,
    fetch_nhl_teams_and_players,
)
from .http_client import RateLimitedRequester
from .storage import ExportManifest, SyncState

logger = logging.getLogger(__name__)


def run_once(config: ScraperConfig) -> None:
    """Execute one full or partial scrape cycle and update `manifest.json`."""
    config.output_dir.mkdir(parents=True, exist_ok=True)
    state_path = config.resolved_state_file()
    sync_state = SyncState.load(state_path)
    manifest = ExportManifest(config.output_dir, season=config.season)
    requester = RateLimitedRequester(
        delay_seconds=config.request_delay_seconds,
        max_retries=config.max_retries,
        backoff_base_seconds=config.backoff_base_seconds,
    )

    logger.info(
        "Starting %s scrape cycle: jobs=%s season=%s output=%s proxy=%s",
        config.sport.upper(),
        ",".join(config.jobs),
        config.season,
        config.output_dir,
        "configured" if config.nba_proxy else "direct",
    )

    aborted_fatally = False
    try:
        if config.sport == "nhl":
            _run_nhl_jobs(config, requester, manifest, sync_state)
        else:
            if "teams" in config.jobs:
                fetch_teams_and_players(config, requester, manifest)
            if "schedule" in config.jobs:
                fetch_schedule(config, requester, manifest)
            if "pbp" in config.jobs:
                fetch_games_and_pbp(config, requester, manifest, sync_state)
            if "shots" in config.jobs:
                fetch_shots(config, requester, manifest)
            if "player_stats" in config.jobs:
                fetch_player_stats(config, requester, manifest)
            if "team_dna" in config.jobs:
                fetch_team_dna_stats(config, requester, manifest)
            if "playtypes" in config.jobs:
                logger.info("Skipping retired 'playtypes' job (no longer used for NBA).")
            if "passing" in config.jobs:
                logger.info("Skipping retired 'passing' job (proxy-free ESPN pipeline uses PBP assist network).")
            if "injuries" in config.jobs:
                if len(config.jobs) > 1:
                    try:
                        fetch_injuries(config, requester, manifest)
                    except ScraperFatalError:
                        raise
                    except Exception as exc:
                        logger.warning(
                            "Injuries job failed (%s); continuing with remaining NBA datasets.",
                            exc,
                        )
                else:
                    fetch_injuries(config, requester, manifest)
            if "highlights" in config.jobs:
                if len(config.jobs) > 1:
                    try:
                        fetch_highlights(config, requester, manifest)
                    except Exception as exc:
                        logger.warning(
                            "Highlights job failed (%s); continuing with remaining NBA datasets.",
                            exc,
                        )
                else:
                    fetch_highlights(config, requester, manifest)
    except ScraperFatalError:
        aborted_fatally = True
        raise
    finally:
        # Avoid touching manifest/sync_state when a run aborts fatally before completing.
        if not aborted_fatally:
            sync_state.save(state_path)
            manifest_path = manifest.save()
            logger.info("Updated manifest at %s (%d files tracked)", manifest_path, len(manifest.entries))


def _run_nhl_jobs(
    config: ScraperConfig,
    requester: RateLimitedRequester,
    manifest: ExportManifest,
    sync_state: SyncState,
) -> None:
    team_abbrs: list[str] = list(config.teams)
    if "teams" in config.jobs or not team_abbrs:
        teams, _ = fetch_nhl_teams_and_players(config, requester, manifest)
        team_abbrs = [t["abbreviation"] for t in teams]

    completed_games: list[dict] = []
    if "schedule" in config.jobs or "pbp" in config.jobs:
        _, completed_games = fetch_nhl_schedule_and_games(config, requester, manifest, team_abbrs)

    if "player_stats" in config.jobs:
        fetch_nhl_player_stats(config, requester, manifest, team_abbrs)

    if "team_stats" in config.jobs:
        if len(config.jobs) > 1:
            try:
                fetch_nhl_team_stats(config, requester, manifest)
            except Exception as exc:
                logger.warning("NHL team_stats job failed (%s); continuing.", exc)
        else:
            fetch_nhl_team_stats(config, requester, manifest)

    if "game_logs" in config.jobs:
        if len(config.jobs) > 1:
            try:
                fetch_nhl_game_logs(config, requester, manifest)
            except Exception as exc:
                logger.warning("NHL game_logs job failed (%s); continuing.", exc)
        else:
            fetch_nhl_game_logs(config, requester, manifest)

    if "injuries" in config.jobs:
        if len(config.jobs) > 1:
            try:
                fetch_nhl_injuries(config, requester, manifest)
            except Exception as exc:
                logger.warning("NHL injuries job failed (%s); continuing.", exc)
        else:
            fetch_nhl_injuries(config, requester, manifest)

    if "highlights" in config.jobs:
        if len(config.jobs) > 1:
            try:
                fetch_nhl_highlights(config, requester, manifest)
            except Exception as exc:
                logger.warning("NHL highlights job failed (%s); continuing.", exc)
        else:
            fetch_nhl_highlights(config, requester, manifest)

    if "pbp" in config.jobs and completed_games:
        fetch_nhl_pbp_and_replays(config, requester, manifest, sync_state, completed_games)


def run_loop(config: ScraperConfig) -> None:
    """Run once, or repeat on an interval if `config.interval_minutes` is configured."""
    if not config.interval_minutes:
        run_once(config)
        return

    interval_seconds = config.interval_minutes * 60
    logger.info("Running in periodic mode every %d minute(s).", config.interval_minutes)
    while True:
        try:
            run_once(config)
        except Exception:
            logger.exception("Scrape cycle failed; will retry on next interval.")
        logger.info("Sleeping %d minute(s) until next run...", config.interval_minutes)
        time.sleep(interval_seconds)
