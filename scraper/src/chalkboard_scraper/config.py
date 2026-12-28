"""Configuration model for the Chalkboard NBA scraper."""

from __future__ import annotations

from dataclasses import dataclass, field
from pathlib import Path
import os

ALL_JOBS = ("teams", "shots", "playtypes", "pbp", "player_stats", "passing", "team_dna", "schedule", "injuries", "highlights", "team_stats", "game_logs")
NBA_DEFAULT_JOBS = ("teams", "shots", "pbp", "player_stats", "passing", "team_dna", "schedule", "injuries", "highlights")
NHL_JOBS = ("teams", "schedule", "player_stats", "team_stats", "game_logs", "pbp", "injuries", "highlights")
SUPPORTED_SPORTS = ("nba", "nhl")


@dataclass(slots=True)
class ScraperConfig:
    """Runtime settings for a scraper invocation."""

    sport: str = "nba"
    season: str = "2024-25"
    season_type: str = "Regular Season"
    output_dir: Path = field(default_factory=lambda: Path("data/nba"))
    state_file: Path | None = None
    jobs: tuple[str, ...] = NBA_DEFAULT_JOBS
    teams: tuple[str, ...] = ()  # Empty means all teams
    max_games: int = 20
    request_delay_seconds: float = 0.8
    timeout_seconds: int = 30
    max_retries: int = 3
    backoff_base_seconds: float = 2.0
    interval_minutes: int | None = None
    include_player_playtypes: bool = False
    nba_proxy: str | None = None
    log_level: str = "INFO"

    def resolved_state_file(self) -> Path:
        if self.state_file is not None:
            return self.state_file
        return self.output_dir / ".scraper_state.json"

    def resolved_logos_dir(self) -> Path:
        base = self.output_dir.parent if self.output_dir.name == self.season else self.output_dir
        return base / "logos"

    @classmethod
    def from_env_defaults(cls) -> "ScraperConfig":
        """Create a config pre-populated with environment variable overrides."""
        output_dir = Path(os.getenv("CHALKBOARD_OUTPUT_DIR", "data/nba"))
        season = os.getenv("CHALKBOARD_SEASON", "2024-25")
        delay = float(os.getenv("CHALKBOARD_REQUEST_DELAY", "0.8"))
        timeout = int(os.getenv("CHALKBOARD_TIMEOUT", "30"))
        nba_proxy = (os.getenv("CHALKBOARD_NBA_PROXY") or "").strip() or None
        return cls(
            season=season,
            output_dir=output_dir,
            request_delay_seconds=delay,
            timeout_seconds=timeout,
            nba_proxy=nba_proxy,
        )
