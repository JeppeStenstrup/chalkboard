---
name: create-stack
title: Create GitHub Stack & Milestone PRs
stage: pr
summary: Split a multi-PR milestone into a real GitHub Stack using gh stack and assign all PRs to the appropriate milestone.
triggers:
  - Splitting a feature or milestone into multiple dependent pull requests
uses:
  - create-pr
  - verify-changes
---

# Create GitHub Stack (Chalkboard)

When work spans multiple dependent pull requests, always publish it as a real **GitHub Stack** using the `gh stack` CLI extension (`github/gh-stack`) rather than only chaining base branches manually.

## 1. Creating the GitHub Stack

- Every PR in the stack must build cleanly on its own base branch and use a Conventional Commit title (`feat(scope): ...`, `fix(scope): ...`, `refactor(scope): ...`).
- Create the stack with `gh stack`:
  - From local branches:
    ```bash
    gh stack init <branch-1> <branch-2> <branch-3>
    gh stack submit
    ```
  - Or link already-created chained PRs (bottom to top) into a native GitHub Stack:
    ```bash
    gh stack link <pr-1> <pr-2> <pr-3>
    ```
- Verify the command outputs a GitHub Stack URL (`https://github.com/JeppeStenstrup/chalkboard/stack/<number>`).
