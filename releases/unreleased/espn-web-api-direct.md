---
kind: fixed
audience: admin
---
**Direct ESPN API host**: Switched NBA and NHL ESPN scraper endpoints from Akamai-fronted site.api.espn.com to site.web.api.espn.com with direct fallback to site.api.espn.com before using the proxy, eliminating HTTP 403 proxy fallbacks on VPS scrape runs.
