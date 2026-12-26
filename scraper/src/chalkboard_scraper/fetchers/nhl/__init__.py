"""NHL data fetchers using the public NHL Web API, Stats REST API, ESPN, YouTube, and EDGE Goal Visualizer sprites."""

from .game_logs import fetch_nhl_game_logs
from .highlights import fetch_nhl_highlights
from .injuries import fetch_nhl_injuries
from .pbp import fetch_nhl_pbp_and_replays
from .player_stats import fetch_nhl_player_stats
from .schedule import fetch_nhl_schedule_and_games
from .team_stats import fetch_nhl_team_stats
from .teams import fetch_nhl_teams_and_players

__all__ = [
    "fetch_nhl_teams_and_players",
    "fetch_nhl_schedule_and_games",
    "fetch_nhl_player_stats",
    "fetch_nhl_team_stats",
    "fetch_nhl_game_logs",
    "fetch_nhl_pbp_and_replays",
    "fetch_nhl_injuries",
    "fetch_nhl_highlights",
]
