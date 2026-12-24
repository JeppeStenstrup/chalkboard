"""NHL data fetchers using the public NHL Web API, Stats REST API, and EDGE Goal Visualizer sprites."""

from .pbp import fetch_nhl_pbp_and_replays
from .player_stats import fetch_nhl_player_stats
from .schedule import fetch_nhl_schedule_and_games
from .teams import fetch_nhl_teams_and_players

__all__ = [
    "fetch_nhl_teams_and_players",
    "fetch_nhl_schedule_and_games",
    "fetch_nhl_player_stats",
    "fetch_nhl_pbp_and_replays",
]
