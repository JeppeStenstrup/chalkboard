---
name: implement-issue
title: Implement Issue
kind: implement
stage: implementation
summary: Implement an open Chalkboard issue on an isolated branch adhering to AGENTS.md rules.
triggers:
  - Implementing an open GitHub issue
uses:
  - verify-changes
feeds_into:
  - create-pr
  - create-stack
---

# Implement Issue (Chalkboard)

## Workflow

1. **Read `AGENTS.md` First**:
   - **NEVER** add unit tests, integration tests, test files, test directories, or test packages.
   - Use `Result` / `Result<T>` / `Error` for expected failures.
   - Use `~/Binaries/dotnet/dotnet ef` for all EF Core migrations.
2. **Respect Architecture Boundaries**:
   - Keep `Chalkboard.Core` dependency-free (no EF Core or ASP.NET Core packages).
   - Keep `Chalkboard.Data` responsible for SQLite persistence, ingestion, and seeding.
   - Keep `Chalkboard.Web` zero-JS (Blazor Interactive Server + SVG/CSS).
3. **Verify**: Run `skills/verify-changes/SKILL.md` (`~/Binaries/dotnet/dotnet build Chalkboard.slnx`).
4. **Commit & PR**: Commit on a feature branch and open a PR (or stacked PR via `gh stack`).
