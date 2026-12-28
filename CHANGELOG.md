# Changelog

> **Source of truth:** [`releases.json`](releases.json) drives both the in-app `/changelog` page and automated GitHub Releases on `v*` tags.

All notable releases of **Weakside** follow zero-padded Calendar Versioning (`YYYY.0M.PATCH`).

## [2026.12.1] - 2026-12-28

### Added
- **Weakside (`WS`) Brand Identity:** Replaced all user-facing legacy branding with Weakside, added `favicon.svg`, inline SVG monogram mark, and branded `NotFound` / `Error` views.
- **Arena Signal Design System:** Unified Dark (Midnight Navy + Electric Cobalt) and Light (Porcelain + Cobalt) color tokens with Signal Amber favorite highlights across components and tables.
- **Shared UI Primitives:** Added `CbChip`, `CbTabBar`, and compact `CbBadge` sizing in `Chalkboard.Components`.
- **Versioning & Release Diagnostics:** Introduced root `VERSION` (`2026.12.1`), CI commit/branch/timestamp build metadata injection, sidebar version badge, and a **Release & Runtime Info** card on `/admin` (also exposed in `/api/admin/status`).

### Changed
- **Streamlined Settings (`/settings`):** Removed duplicated Admin scraper controls (moved exclusively to `/admin`), eliminated redundant Save buttons, and switched preferences to instant auto-save with toast confirmations.
- **Shell & Topbar:** Added quick Light/Dark theme toggle in the topbar and removed redundant navigation buttons.
