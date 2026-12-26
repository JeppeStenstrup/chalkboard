"""Fetch NHL play-by-play, extracted shots, shift charts, and 10 FPS goal replay sprites."""

from __future__ import annotations

import logging
from typing import Any

import requests

from ...config import ScraperConfig
from ...http_client import RateLimitedRequester
from ...storage import ExportManifest, SyncState, write_json_atomic
from .teams import NHL_HEADERS, NHL_WEB_BASE, _int, _localized

logger = logging.getLogger(__name__)

NHL_SHIFTS_URL = "https://api.nhle.com/stats/rest/en/shiftcharts"
SHOT_EVENT_TYPES = {"goal", "shot-on-goal", "missed-shot", "blocked-shot"}


def _parse_mmss(clock: str | None) -> float | None:
    if not clock or ":" not in clock:
        return None
    parts = clock.strip().split(":")
    try:
        return int(parts[0]) * 60.0 + float(parts[1])
    except (ValueError, IndexError):
        return None


def _build_roster_map(pbp_payload: dict[str, Any]) -> tuple[dict[int, str], dict[int, int]]:
    names: dict[int, str] = {}
    teams: dict[int, int] = {}
    for spot in pbp_payload.get("rosterSpots", []) or []:
        pid = _int(spot.get("playerId"))
        if pid <= 0:
            continue
        first = _localized(spot.get("firstName"))
        last = _localized(spot.get("lastName"))
        names[pid] = f"{first} {last}".strip()
        tid = _int(spot.get("teamId"))
        if tid > 0:
            teams[pid] = tid
    return names, teams


def _format_event_description(
    event_type: str,
    details: dict[str, Any],
    roster_names: dict[int, str],
) -> tuple[int | None, str | None, str]:
    """Return (primary_player_id, primary_player_name, human_description)."""
    if event_type == "goal":
        scorer_id = _int(details.get("scoringPlayerId")) or None
        a1_id = _int(details.get("assist1PlayerId")) or None
        a2_id = _int(details.get("assist2PlayerId")) or None
        scorer = roster_names.get(scorer_id or 0, f"#{scorer_id}") if scorer_id else "Unknown"
        shot_type = str(details.get("shotType") or "shot")
        assists = [roster_names.get(aid, f"#{aid}") for aid in (a1_id, a2_id) if aid]
        assist_text = f" (Assists: {', '.join(assists)})" if assists else " (Unassisted)"
        return scorer_id, scorer, f"GOAL by {scorer} — {shot_type}{assist_text}"

    if event_type in ("shot-on-goal", "missed-shot", "blocked-shot"):
        shooter_id = _int(details.get("shootingPlayerId")) or None
        shooter = roster_names.get(shooter_id or 0, "Unknown") if shooter_id else "Unknown"
        shot_type = str(details.get("shotType") or "shot")
        label = event_type.replace("-", " ").title()
        return shooter_id, shooter, f"{label}: {shooter} ({shot_type})"

    if event_type == "hit":
        hitter_id = _int(details.get("hittingPlayerId")) or None
        hittee_id = _int(details.get("hitteePlayerId")) or None
        hitter = roster_names.get(hitter_id or 0, "Unknown") if hitter_id else "Unknown"
        hittee = roster_names.get(hittee_id or 0, "Unknown") if hittee_id else "Unknown"
        return hitter_id, hitter, f"Hit: {hitter} on {hittee}"

    if event_type == "faceoff":
        win_id = _int(details.get("winningPlayerId")) or None
        lose_id = _int(details.get("losingPlayerId")) or None
        winner = roster_names.get(win_id or 0, "Unknown") if win_id else "Unknown"
        loser = roster_names.get(lose_id or 0, "Unknown") if lose_id else "Unknown"
        return win_id, winner, f"Faceoff won by {winner} vs {loser}"

    if event_type == "penalty":
        pid = _int(details.get("committedByPlayerId")) or None
        player = roster_names.get(pid or 0, "Team") if pid else "Team"
        desc_key = str(details.get("descKey") or "penalty")
        dur = _int(details.get("duration"), 2)
        return pid, player, f"Penalty: {player} — {desc_key} ({dur} min)"

    if event_type in ("giveaway", "takeaway"):
        pid = _int(details.get("playerId")) or None
        player = roster_names.get(pid or 0, "Unknown") if pid else "Unknown"
        return pid, player, f"{event_type.title()}: {player}"

    return None, None, event_type.replace("-", " ").title()


def _normalize_sprite_frames(raw_frames: Any) -> list[dict[str, Any]]:
    """Compact 10 FPS sprite JSON into lightweight frame records for SVG playback."""
    if not isinstance(raw_frames, list):
        return []
    frames: list[dict[str, Any]] = []
    for raw in raw_frames:
        if not isinstance(raw, dict):
            continue
        ts = _int(raw.get("timeStamp"))
        on_ice = raw.get("onIce") or {}
        entities: list[dict[str, Any]] = []
        for key, item in on_ice.items():
            if not isinstance(item, dict):
                continue
            x = item.get("x")
            y = item.get("y")
            if x is None or y is None:
                continue
            is_puck = str(key) == "1" or _int(item.get("id")) == 1 or not item.get("playerId")
            entities.append(
                {
                    "is_puck": is_puck,
                    "player_id": None if is_puck else (_int(item.get("playerId")) or None),
                    "team_abbrev": None if is_puck else (str(item.get("teamAbbrev") or "") or None),
                    "sweater": None if is_puck else (_int(item.get("sweaterNumber")) or None),
                    "x": round(float(x), 1),
                    "y": round(float(y), 1),
                }
            )
        if entities:
            frames.append({"ts": ts, "entities": entities})
    return frames


def fetch_nhl_pbp_and_replays(
    config: ScraperConfig,
    requester: RateLimitedRequester,
    manifest: ExportManifest,
    sync_state: SyncState,
    completed_games: list[dict[str, Any]],
) -> int:
    """Export per-game PBP, extracted shots, shift charts, and 10 FPS goal replays."""
    session = requests.Session()
    session.headers.update(NHL_HEADERS)

    targets = completed_games[: config.max_games] if config.max_games >= 0 else completed_games
    replay_limit = min(len(targets), 15) if config.max_games < 0 or config.max_games > 15 else len(targets)
    fetched_count = 0

    for target_idx, game in enumerate(targets):
        game_id = game["game_id"]
        pbp_path = config.output_dir / "pbp" / f"{game_id}.json"

        if game_id in sync_state.synced_pbp_game_ids and pbp_path.exists():
            logger.debug("Skipping already-synced NHL PBP for game %s", game_id)
            continue

        logger.info(
            "Fetching NHL PBP + shifts + goal replays for game %s (%s @ %s on %s)...",
            game_id,
            game["away_team_abbreviation"],
            game["home_team_abbreviation"],
            game["game_date"],
        )

        try:
            raw_pbp = requester.execute(
                f"NHL.PBP({game_id})",
                lambda gid=game_id: _get_json(
                    session,
                    f"{NHL_WEB_BASE}/gamecenter/{gid}/play-by-play",
                    config.timeout_seconds,
                ),
            )
        except Exception:
            logger.warning("Failed to fetch NHL PBP for %s; skipping.", game_id)
            continue

        roster_names, _ = _build_roster_map(raw_pbp)
        home_id = _int((raw_pbp.get("homeTeam") or {}).get("id"))
        away_id = _int((raw_pbp.get("awayTeam") or {}).get("id"))
        home_abbr = str((raw_pbp.get("homeTeam") or {}).get("abbrev") or game["home_team_abbreviation"])
        away_abbr = str((raw_pbp.get("awayTeam") or {}).get("abbrev") or game["away_team_abbreviation"])

        team_id_to_abbr: dict[int, str] = {}
        if home_id:
            team_id_to_abbr[home_id] = home_abbr
        if away_id:
            team_id_to_abbr[away_id] = away_abbr

        events: list[dict[str, Any]] = []
        shots: list[dict[str, Any]] = []
        replays: list[dict[str, Any]] = []
        last_home = 0
        last_away = 0

        for idx, play in enumerate(raw_pbp.get("plays", []) or [], start=1):
            event_id = _int(play.get("eventId"), idx)
            period = _int((play.get("periodDescriptor") or {}).get("number"), 1)
            time_in_period = str(play.get("timeInPeriod") or "00:00")
            time_remaining = str(play.get("timeRemaining") or "00:00")
            sec_rem = _parse_mmss(time_remaining)
            event_type = str(play.get("typeDescKey") or "")
            situation_code = str(play.get("situationCode") or "")
            details = play.get("details") or {}

            owner_team_id = _int(details.get("eventOwnerTeamId")) or None
            owner_abbr = team_id_to_abbr.get(owner_team_id or 0)

            if event_type == "goal":
                if details.get("homeScore") is not None:
                    last_home = _int(details.get("homeScore"))
                if details.get("awayScore") is not None:
                    last_away = _int(details.get("awayScore"))

            x_coord = details.get("xCoord")
            y_coord = details.get("yCoord")
            x_val = int(round(float(x_coord))) if x_coord is not None else None
            y_val = int(round(float(y_coord))) if y_coord is not None else None
            zone_code = str(details.get("zoneCode") or "") or None
            shot_type = str(details.get("shotType") or "") or None

            player_id, player_name, description = _format_event_description(
                event_type, details, roster_names
            )
            assist1_id = _int(details.get("assist1PlayerId")) or None
            assist2_id = _int(details.get("assist2PlayerId")) or None
            goalie_id = _int(details.get("goalieInNetId")) or None
            ppt_url = str(play.get("pptReplayUrl") or "") or None

            events.append(
                {
                    "event_id": event_id,
                    "period": period,
                    "time_in_period": time_in_period,
                    "time_remaining": time_remaining,
                    "seconds_remaining": sec_rem,
                    "situation_code": situation_code or None,
                    "team_id": owner_team_id,
                    "team_abbreviation": owner_abbr,
                    "player_id": player_id,
                    "player_name": player_name,
                    "assist1_player_id": assist1_id,
                    "assist1_player_name": roster_names.get(assist1_id) if assist1_id else None,
                    "assist2_player_id": assist2_id,
                    "assist2_player_name": roster_names.get(assist2_id) if assist2_id else None,
                    "goalie_id": goalie_id,
                    "event_type": event_type,
                    "shot_type": shot_type,
                    "zone_code": zone_code,
                    "x_coord": x_val,
                    "y_coord": y_val,
                    "score_home": last_home,
                    "score_away": last_away,
                    "description": description,
                    "has_goal_replay": bool(ppt_url),
                }
            )

            if event_type in SHOT_EVENT_TYPES and x_val is not None and y_val is not None:
                shots.append(
                    {
                        "game_id": game_id,
                        "event_id": event_id,
                        "game_date": game["game_date"],
                        "period": period,
                        "time_in_period": time_in_period,
                        "team_abbreviation": owner_abbr or "",
                        "player_id": player_id or 0,
                        "player_name": player_name or "Unknown",
                        "goalie_id": goalie_id,
                        "goalie_name": roster_names.get(goalie_id) if goalie_id else None,
                        "event_type": event_type,
                        "shot_type": shot_type or "wrist",
                        "zone_code": zone_code or "O",
                        "situation_code": situation_code or "1551",
                        "x_coord": x_val,
                        "y_coord": y_val,
                        "is_goal": event_type == "goal",
                    }
                )

            if event_type == "goal" and ppt_url and target_idx < replay_limit:
                try:
                    raw_sprite = requester.execute(
                        f"NHL.GoalReplay({game_id}, ev{event_id})",
                        lambda u=ppt_url: _get_json(session, u, config.timeout_seconds),
                    )
                    frames = _normalize_sprite_frames(raw_sprite)
                    if frames:
                        replays.append(
                            {
                                "game_id": game_id,
                                "event_id": event_id,
                                "period": period,
                                "time_in_period": time_in_period,
                                "team_abbreviation": owner_abbr or "",
                                "scorer_player_id": player_id,
                                "scorer_name": player_name or "Unknown",
                                "description": description,
                                "home_team_abbreviation": home_abbr,
                                "away_team_abbreviation": away_abbr,
                                "frame_count": len(frames),
                                "frames": frames,
                            }
                        )
                except Exception:
                    logger.debug("Goal replay sprite unavailable for %s ev%d", game_id, event_id)

        # Fetch shift chart for Rotation Gantt
        shifts: list[dict[str, Any]] = []
        try:
            raw_shifts = requester.execute(
                f"NHL.Shifts({game_id})",
                lambda gid=game_id: _get_json(
                    session,
                    f"{NHL_SHIFTS_URL}?cayenneExp=gameId={gid}",
                    config.timeout_seconds,
                ),
            )
            for s_row in raw_shifts.get("data", []) or []:
                if _int(s_row.get("typeCode")) == 505:
                    continue
                dur_str = str(s_row.get("duration") or "")
                start_str = str(s_row.get("startTime") or "")
                end_str = str(s_row.get("endTime") or "")
                if not start_str or not end_str:
                    continue
                shifts.append(
                    {
                        "game_id": game_id,
                        "player_id": _int(s_row.get("playerId")),
                        "player_name": f"{s_row.get('firstName') or ''} {s_row.get('lastName') or ''}".strip(),
                        "team_abbreviation": str(s_row.get("teamAbbrev") or "").upper(),
                        "period": _int(s_row.get("period"), 1),
                        "shift_number": _int(s_row.get("shiftNumber"), 1),
                        "start_time": start_str,
                        "end_time": end_str,
                        "start_seconds": int(_parse_mmss(start_str) or 0),
                        "end_seconds": int(_parse_mmss(end_str) or 0),
                        "duration_seconds": int(_parse_mmss(dur_str) or 0),
                    }
                )
        except Exception:
            logger.warning("Failed to fetch shift chart for game %s; continuing without shifts.", game_id)

        # Write PBP + shots + shifts + goal replays atomically
        p_digest, p_size = write_json_atomic(
            pbp_path,
            {
                "game_id": game_id,
                "season": config.season,
                "game_date": game["game_date"],
                "home_team_abbreviation": home_abbr,
                "away_team_abbreviation": away_abbr,
                "events": events,
            },
        )
        manifest.record_file("nhl_pbp", pbp_path, len(events), p_digest, p_size)

        shots_path = config.output_dir / "shots" / f"{game_id}.json"
        sh_digest, sh_size = write_json_atomic(
            shots_path,
            {"game_id": game_id, "season": config.season, "shots": shots},
        )
        manifest.record_file("nhl_shots", shots_path, len(shots), sh_digest, sh_size)

        if shifts:
            shifts_path = config.output_dir / "shifts" / f"{game_id}.json"
            sf_digest, sf_size = write_json_atomic(
                shifts_path,
                {"game_id": game_id, "season": config.season, "shifts": shifts},
            )
            manifest.record_file("nhl_shifts", shifts_path, len(shifts), sf_digest, sf_size)

        if replays:
            replays_path = config.output_dir / "replays" / f"{game_id}.json"
            rp_digest, rp_size = write_json_atomic(
                replays_path,
                {"game_id": game_id, "season": config.season, "replays": replays},
            )
            manifest.record_file("nhl_replays", replays_path, len(replays), rp_digest, rp_size)

        sync_state.synced_pbp_game_ids.add(game_id)
        fetched_count += 1
        logger.info(
            "Wrote NHL game %s: %d events, %d shots, %d shifts, %d goal replays",
            game_id,
            len(events),
            len(shots),
            len(shifts),
            len(replays),
        )

    return fetched_count


def _get_json(session: requests.Session, url: str, timeout: int) -> Any:
    resp = session.get(url, timeout=timeout)
    resp.raise_for_status()
    return resp.json()
