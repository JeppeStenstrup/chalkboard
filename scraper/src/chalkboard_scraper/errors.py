"""Fatal scraper exceptions and structured failure-reason markers for C# observability."""

from __future__ import annotations

FAILURE_MARKER_PREFIX = "CHALKBOARD_FAILURE_REASON:"


class ScraperFatalError(RuntimeError):
    """Non-retryable fatal scraper error with a machine-readable reason code.

    Intentionally inherits from RuntimeError (not requests.RequestException,
    ConnectionError, TimeoutError, or ValueError) so RateLimitedRequester will
    never retry it and jobs fail fast without clobbering existing data.
    """

    def __init__(self, reason_code: str, summary: str) -> None:
        self.reason_code = reason_code.strip().upper()
        self.summary = summary.strip()
        super().__init__(f"{self.reason_code}: {self.summary}")

    def format_marker_line(self) -> str:
        return f"{FAILURE_MARKER_PREFIX} {self.reason_code} | {self.summary}"
