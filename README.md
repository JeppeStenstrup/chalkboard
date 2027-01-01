# Weakside

**NBA & NHL Visual Game Intelligence** — free, ad-free, zero betting odds, and publicly audited predictions.

Weakside delivers frozen pre-game tactical blueprints before tip-off/puck-drop and 60-second post-game autopsies right after the buzzer, pairing stylistic Team DNA clashes, Process vs. Luck analysis, shot charts, film study, and shareable visual game cards.

## Key Capabilities

- **Pre-Game Blueprints & Post-Game Autopsies (`/game/{id}`):** Frozen pre-game win probabilities, style-clash alerts, graded pre-game keys (`Held` / `Broke`), Score-Flow River, Four Factors / Four Pillars, Rotation & Shift Gantts, Process vs. Luck, and official highlight links.
- **Audited Prediction Ledger & DNA Evolution (`/dna-evolution`):** Every pre-game projection is frozen before tip/puck-drop and publicly graded after the final buzzer.
- **Shareable Visual Cards & Reddit Export (`/api/cards/...`):** Server-rendered 1200x630 team-colored PNG & SVG cards, dynamic OpenGraph social previews for Discord/X/Reddit/Bluesky, and 1-click Reddit Markdown breakdowns.
- **Guest-First UX:** Full browsing, favorites, timezone, clock, and Dark/Light theme persistence stored in an HttpOnly cookie with zero account required.
- **First-Party Usage Telemetry (`/admin`):** Zero-JS, ad-blocker-proof server-side analytics with daily salted visitor hashes, social unfurl tracking, and automatic PostgreSQL rollups.

## Architecture

- **`scraper/` (Python):** Proxy-free ESPN NBA and NHL Public API workers exporting atomic, versioned JSON + `manifest.json` into `data/nba/` and `data/nhl/`.
- **Backend (C# / ASP.NET Core + EF Core + PostgreSQL + .NET Aspire):** `ChalkboardDbContext` (`IDbContextFactory`) on PostgreSQL, source-generated `Mediator` CQRS (`Chalkboard.Application`), `Result`/`Error` Railway Oriented Programming (`Chalkboard.Core`), and `Chalkboard.Worker` for dynamic game-day scrape waves, automatic snapshot freezing, and usage rollups.
- **Frontend (Blazor Interactive Server):** Zero-JavaScript inline `<svg>` + CSS transitions, shared `Chalkboard.Components` UI library, and server-side PNG card rasterization via `Svg.Skia` + `SkiaSharp`.

## Roadmap

Tracked in [GitHub Milestones](https://github.com/JeppeStenstrup/chalkboard/milestones):

- **Core Platform (`M1`–`M9`, `M11`–`M22`):** Completed — NBA & NHL scrapers, PostgreSQL ingestion, Team DNA & Prediction Ledger, Games/Teams/Shots/Film Study/Fun Stats, user accounts, and VPS deployment.
- **Get-Out-of-Beta (`M24`–`M27`):**
  - **M24:** Guest-First UX & Hero Game War Room
  - **M25:** Shareable Visual Cards, OpenGraph & Reddit Export
  - **M26:** Fast Post-Game Sync & NHL Public Launch
  - **M27:** Soft Launch, Metric Iteration & Exit Beta (v1.0)

## Quickstart (Scraper)

See [`scraper/README.md`](scraper/README.md) for setup, CLI flags, and scheduling instructions.
