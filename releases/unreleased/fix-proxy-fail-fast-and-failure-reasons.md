---
kind: fixed
audience: admin
---
**Fail-fast proxy handling and automatic failure reasons**: NBA scraper jobs now abort immediately without modifying existing files or database rows if both direct and fallback proxy calls fail, and failed runs automatically deduce a concise failure reason in Admin and Sync without storing full logs on every run.
