---
name: verify-changes
title: Verify Chalkboard Build & Rules
stage: verification
summary: Validate Chalkboard.slnx compilation, EF Core migration sync, no-tests policy, and worktree cleanliness.
triggers:
  - Before committing or opening any PR
---

# Verify Chalkboard Build & Rules

Run these checks before committing any code change.

## Verification Gates

1. **Build Full Solution**:
   ```bash
   ~/Binaries/dotnet/dotnet build Chalkboard.slnx
   ```
   Ensure zero build errors and zero warnings.
2. **EF Core Migration Sync** (when modifying entities/DbContext):
   ```bash
   ~/Binaries/dotnet/dotnet ef migrations has-pending-model-changes \
     --project src/Chalkboard.Data \
     --startup-project src/Chalkboard.Web
   ```
3. **Enforce No-Tests Policy (`AGENTS.md`)**:
   - Verify `git status` and `git diff` introduce **zero** `*Test*` files, `tests/` directories, or testing packages.
4. **Clean Worktree**:
   - Ensure no local SQLite `.db` files, `data/` outputs, or secrets are tracked before committing.
