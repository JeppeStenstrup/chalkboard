# Release Notes

Weakside uses one Markdown file per release (`releases/YYYY.0M.PATCH.md`) and small per-PR fragments in `releases/unreleased/`.

## Adding a Note on a Feature or Fix PR

Create a file in `releases/unreleased/<short-slug>.md`:

```markdown
---
kind: new
audience: user
---
**Short title**: Plain, neutral description of what changed.
```

### Rules
- `kind`: `new`, `improved`, or `fixed`
- `audience`: `user` (shown on `/changelog`) or `admin` (hidden behind the admin toggle)
- Format: strictly `**<title>**: <text>` using plain text and neutral wording (no em-dashes or en-dashes)
- For internal chores that do not need a note, apply the `skip-changelog` label on the PR

## Automatic Rollup
- Merging into `rc/YYYY.0M` automatically rolls all `releases/unreleased/*.md` fragments into `releases/YYYY.0M.1.md`, bumps `VERSION`, and updates the draft release overview PR into `main`.
- Merging or pushing to `patch/YYYY.0M.P` automatically rolls fragments into `releases/YYYY.0M.P.md` and bumps `VERSION`.
