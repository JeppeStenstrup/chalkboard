---
kind: fixed
audience: admin
---
**ESPN scraper 403 fix**: Aligned ESPN NBA request headers with the working injuries client, replaced the dynamic team-directory call with a static 30-team ESPN ID map, and added automatic proxy fallback if a direct cloud request receives HTTP 403 or 429.
