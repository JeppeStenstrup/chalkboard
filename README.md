# Chalkboard

An active-learning NBA basketball study app focused on recognizing plays, defensive coverages, shot profiles, team DNA, and game situations.

## Architecture

- **`scraper/` (Python):** Periodic worker that pulls NBA teams, players, schedules, injuries, shot charts, Synergy play-type frequencies, and play-by-play logs via `nba_api` and writes atomic, versioned JSON exports + `manifest.json`.
- **Backend (C# / ASP.NET Core + EF Core + PostgreSQL + .NET Aspire):** Uses `ChalkboardDbContext` (`IDbContextFactory`) on PostgreSQL, source-generated `Mediator` CQRS handlers (`Chalkboard.Application`), `Result`/`Error` Railway Oriented Programming (`Chalkboard.Core`), and `Chalkboard.Worker` for scheduled ingestion and background jobs.
- **Frontend (Blazor Interactive Server):** Zero-JavaScript inline SVG + CSS-animated half-court renderer and shared `Chalkboard.Components` UI library covering playbooks, spaced-repetition quizzes, shot charts, film study, Games & Teams hubs, Team DNA / prediction ledger, and role-based user accounts.

## Roadmap

Tracked in [GitHub Milestones](https://github.com/JeppeStenstrup/chalkboard/milestones):

- **Completed (`M1`–`M9`, `M11`–`M12`, `M14`–`M22`):** Python scraper, PostgreSQL/EF Core ingestion, half-court SVG playbook & quizzes, shot charts & film study, stats DataGrid & Fun Stats Lab, Games & Teams hubs, schedules/injuries/game prep, Team DNA & prediction ledger, and role-based user accounts.
- **Remaining:**
  - **M10:** UI/UX Polish & Navigation Cleanup
  - **M13:** Hosting, Nightly Sync & Deployment (Oracle VPS & Raspberry Pi SOCKS5 proxy)

## Quickstart (Scraper)

See [`scraper/README.md`](scraper/README.md) for setup, CLI flags, and scheduling instructions.
