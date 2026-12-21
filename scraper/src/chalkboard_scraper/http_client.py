"""Rate-limiting and retry helpers for stats.nba.com requests."""

from __future__ import annotations

import logging
import time
from typing import Callable, TypeVar

import requests

logger = logging.getLogger(__name__)

T = TypeVar("T")

RETRYABLE_EXCEPTIONS = (
    requests.exceptions.RequestException,
    TimeoutError,
    ConnectionError,
    ValueError,  # stats.nba.com occasionally returns empty/malformed JSON under load
)


class RateLimitedRequester:
    """Enforces a polite minimum interval between requests and retries transient failures."""

    def __init__(
        self,
        delay_seconds: float = 0.8,
        max_retries: int = 3,
        backoff_base_seconds: float = 2.0,
        sleep_fn: Callable[[float], None] = time.sleep,
        monotonic_fn: Callable[[], float] = time.monotonic,
    ) -> None:
        self.delay_seconds = max(0.0, delay_seconds)
        self.max_retries = max(0, max_retries)
        self.backoff_base_seconds = max(0.1, backoff_base_seconds)
        self._sleep = sleep_fn
        self._monotonic = monotonic_fn
        self._last_request_ts: float | None = None

    def _wait_for_rate_limit(self) -> None:
        if self._last_request_ts is None or self.delay_seconds <= 0:
            return
        elapsed = self._monotonic() - self._last_request_ts
        remaining = self.delay_seconds - elapsed
        if remaining > 0:
            self._sleep(remaining)

    def execute(self, label: str, fn: Callable[[], T]) -> T:
        """Execute an NBA API call with pacing and exponential backoff retries."""
        attempt = 0
        while True:
            self._wait_for_rate_limit()
            self._last_request_ts = self._monotonic()
            try:
                return fn()
            except RETRYABLE_EXCEPTIONS as exc:
                attempt += 1
                if attempt > self.max_retries:
                    logger.error(
                        "Request '%s' failed permanently after %d attempts: %s",
                        label,
                        attempt,
                        exc,
                    )
                    raise
                backoff = self.backoff_base_seconds * (2 ** (attempt - 1))
                logger.warning(
                    "Request '%s' failed (attempt %d/%d): %s. Retrying in %.1fs...",
                    label,
                    attempt,
                    self.max_retries + 1,
                    exc,
                    backoff,
                )
                self._sleep(backoff)
