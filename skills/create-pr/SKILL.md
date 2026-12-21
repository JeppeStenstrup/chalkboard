---
name: create-pr
title: Create Pull Request
stage: pr
summary: Prepare a pull request linking the issue, milestone, architecture impact, and Chalkboard.slnx build verification.
triggers:
  - Creating a pull request from a completed implementation branch
uses:
  - verify-changes
---

# Create Pull Request (Chalkboard)

Structure pull requests so maintainers and reviewers have complete context.

## Pull Request Template

1. **Title**: Conventional Commit format (`feat(data): ...`, `feat(web): ...`, `feat(scraper): ...`, `fix(ingestion): ...`).
2. **Milestone**: Assign to the corresponding `M<N>: <Title>` milestone.
3. **Stacked PRs**: When opening multiple dependent PRs, link them into a native GitHub Stack using `gh stack` — see `skills/create-stack/SKILL.md`.
4. **Linked Issue**: `Closes #<issue-number>`.
5. **Verification**: Confirm `~/Binaries/dotnet/dotnet build Chalkboard.slnx` succeeded cleanly and `AGENTS.md` rules (including the no-tests policy) are satisfied.
