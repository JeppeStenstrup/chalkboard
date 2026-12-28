# Repository guidelines and rules

## CRITICAL RULE: NEVER ADD TESTS

- **DO NOT** write, generate, or add any unit tests, integration tests, end-to-end tests, or test projects under any circumstances.
- **DO NOT** create test files (e.g., `*Test*.cs`, `*Tests.cs`, `*.spec.*`, `*.test.*`, `test_*.py`).
- **DO NOT** create test directories (e.g., `tests/`, `test/`).
- **DO NOT** add testing packages, test frameworks (e.g., xUnit, NUnit, MSTest, Moq, Coverlet, pytest), or test runners to any project or solution.
- Running the scraper or app manually to verify behavior is fine; adding automated test suites is strictly forbidden.
- This rule is absolute and applies to all AI assistants and contributors.

## Repository layout

Keep every component in its designated folder:

- `scraper/`: Periodic Python NBA data worker (`nba_api`) exporting atomic JSON + `manifest.json` into `data/nba/`.
- `src/Chalkboard.AppHost/`: .NET Aspire orchestrator (`chalkboard-web` + explicit-start `nba-scraper` resource).
- `src/Chalkboard.ServiceDefaults/`: Shared .NET Aspire OpenTelemetry, health checks (`/health`, `/alive`), resilience, and service discovery defaults.
- `src/Chalkboard.Core/`: Pure domain models, Playbook schema records, and `Result`/`Error` ROP primitives (zero EF Core or ASP.NET dependencies).
- `src/Chalkboard.Application/`: CQRS queries, commands, and handlers powered by open-source source-generated `Mediator` (`Mediator.Abstractions` + `Mediator.SourceGenerator`).
- `src/Chalkboard.Components/`: Shared Blazor Razor Class Library (`Cb*` UI primitives, badges, buttons, cards, inputs, modals, tables, toasts, and CSS design tokens).
- `src/Chalkboard.Data/`: EF Core PostgreSQL `ChalkboardDbContext` (registered via `IDbContextFactory<ChalkboardDbContext>`), entity configurations, migrations, scraper JSON ingestion services, and Playbook seeders.
- `src/Chalkboard.Web/`: Blazor Interactive Server web app (thin `.razor` pages dispatching `IMediator` queries/commands and handling outcomes via `.HandleAsync(...)`; zero-JavaScript inline SVG + CSS transitions).

## Error handling & Railway Oriented Programming (`Result` vs exceptions)

Railway Oriented Programming (ROP) with `Result`, `Result<T>`, and `Error` (`Chalkboard.Core.Common`) is the standard pattern for handling expected failures:

- Use `Result`, `Result<T>`, and `Error` for all **expected** failures: missing scraper manifest/files, invalid JSON payloads, missing entities, validation errors, and business-rule rejections.
- Prefer composing multi-step operations along the railway with `Bind` and `Map` rather than premature unwrapping.
- Reserve exceptions strictly for **unexpected** failures: programming bugs, startup/DI misconfiguration, `OperationCanceledException`, and unrecoverable infrastructure errors.

## EF Core Migrations

- Never hand-create EF Core migration files, `.Designer.cs`, or `*ModelSnapshot.cs`, and never hand-edit `.Designer.cs` or `*ModelSnapshot.cs`.
- Always use `~/Binaries/dotnet/dotnet ef migrations add <Name> --project src/Chalkboard.Data --startup-project src/Chalkboard.Web`.

## Zero-JavaScript Blazor Interactive Server & CQRS

- Prefer inline `<svg>` + CSS transitions (`transition: transform`) and standard Blazor event handlers (`@onclick`, `@onmouseover`) over JavaScript interop.
- Keep `.razor` pages thin: inject `IMediator` (not `Chalkboard.Data.*Service`), dispatch `IQuery<Result<T>>` / `ICommand<Result>` requests, and handle outcomes via `.HandleAsync(onSuccess: ..., onFailure: ...)`.
- Never add `DbContext` concurrency guards, `CancellationTokenSource`, or query-lifetime `IDisposable` patterns to `.razor` pages — `ChalkboardDbContext` is registered via `AddDbContextFactory<ChalkboardDbContext>` and each data operation creates and disposes its own short-lived `DbContext`.

## Release & PR Workflow

Keep feature/fix PRs strictly separate from release (version bump) PRs:

- **Feature / Fix PRs (`feat/*`, `fix/*`, `chore/*`):**
  - Target the active release branch (`patch/YYYY.0M.P` for patch releases or `rc/YYYY.0M` for monthly releases), **never** `main` directly unless explicitly requested.
  - Contain only code/feature changes plus a small release-note fragment in `releases/unreleased/<slug>.md` (following `releases/README.md`: `**<title>**: <text>`, no em-dashes/en-dashes), or the `skip-changelog` label for internal chores.
  - **Never** edit `VERSION` or `releases/YYYY.0M.P.md` in a feature/fix PR.
  - Attach the matching GitHub Milestone (`vYYYY.0M.P`) when creating the PR.
- **Release / Version Bump PRs (`patch/YYYY.0M.P` or `rc/YYYY.0M` -> `main`):**
  - Managed automatically by `.github/workflows/rollup-release-notes.yaml` when PRs merge into the release branch.
  - **Title:** `vYYYY.0M.P` (matching `VERSION`).
  - **Description:** clean overview showing the Milestone, the list of PRs merged into the release branch, and the rolled-up release notes.

