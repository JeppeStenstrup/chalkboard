# Chalkboard NBA Scraper

Periodic Python worker that pulls NBA data via [`nba_api`](https://github.com/swar/nba_api) and exports clean, versioned JSON files with a `manifest.json` index for the C# backend to ingest into SQLite.

## Setup

```bash
cd scraper
python3 -m venv .venv
source .venv/bin/activate
pip install -e .
```

## Usage

Run all jobs for a season (writes to `../data/nba/` by default):

```bash
chalkboard-scraper --season 2024-25 --output-dir ../data/nba
```

Run specific jobs or limit to specific teams (great for fast dev runs):

```bash
chalkboard-scraper --jobs teams shots --teams DEN BOS GSW --season 2024-25
chalkboard-scraper --jobs playtypes --season 2024-25
chalkboard-scraper --jobs pbp --max-games 10 --season 2024-25
```

Run periodically in a loop (e.g. every 6 hours):

```bash
chalkboard-scraper --interval-minutes 360 --season 2024-25
```

### Cron Example

Run daily at 06:00:

```cron
0 6 * * * /path/to/chalkboard/scraper/.venv/bin/chalkboard-scraper --season 2024-25 --output-dir /path/to/chalkboard/data/nba >> /var/log/chalkboard-scraper.log 2>&1
```

## Output Contract (for C# Consumer)

Every run atomically writes JSON files and updates `manifest.json`:

```text
data/nba/
├── manifest.json          # Schema version, timestamp, season, file paths, record counts, SHA-256 checksums
├── teams.json             # NBA teams
├── players.json           # Active players for the season
├── play_types.json        # Team Synergy offensive play-type frequencies & PPP
├── games.json             # Recent completed games metadata
├── shots/
│   ├── DEN.json           # Normalized shot chart events (LOC_X, LOC_Y, zone, made, etc.)
│   └── ...
└── pbp/
    ├── 0022400123.json    # Play-by-play events with clutch flags & score margin
    └── ...
```

The C# ingestion service can read `manifest.json`, compare each file's `sha256` against its last ingested hash, and only process changed files.
