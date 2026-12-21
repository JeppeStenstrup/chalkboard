# Chalkboard

An active-learning NBA basketball study app focused on recognizing plays, defensive coverages, shot profiles, and game situations.

## Architecture

- **`scraper/` (Python):** Periodic worker that pulls NBA teams, players, shot charts, Synergy play-type frequencies, and play-by-play logs via `nba_api` and writes atomic, versioned JSON exports + `manifest.json`.
- **Backend (C# / ASP.NET Core + EF Core + SQLite):** Owns the SQLite database schema, ingests the Python scraper's JSON exports, and serves curated playbook data and quiz spaced-repetition progress.
- **Frontend (Blazor Interactive Server):** Zero-JavaScript interactive half-court SVG renderer with CSS-animated keyframes for playbook browsing, recognition quizzes, shot charts, and film study.

## Roadmap

Tracked in [GitHub Milestones](https://github.com/JeppeStenstrup/chalkboard/milestones):

1. **M1:** NBA Data Scraper (Python)
2. **M2:** Backend, SQLite & Scraper Ingestion (C#)
3. **M3:** Half-Court SVG Engine & Playbook Sandbox
4. **M4:** Play Recognition Quizzes & Active Learning
5. **M5:** NBA Data Integration — Shot Charts & Film Study

## Quickstart (Scraper)

See [`scraper/README.md`](scraper/README.md) for setup, CLI flags, and scheduling instructions.
