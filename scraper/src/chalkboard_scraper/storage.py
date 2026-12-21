"""Atomic JSON storage, incremental sync state, and manifest generation."""

from __future__ import annotations

from dataclasses import dataclass, field
from datetime import datetime, timezone
import hashlib
import json
import os
from pathlib import Path
import tempfile
from typing import Any

from . import SCHEMA_VERSION


def utc_now_iso() -> str:
    return datetime.now(timezone.utc).isoformat().replace("+00:00", "Z")


def sha256_bytes(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def write_json_atomic(path: Path, payload: Any) -> tuple[str, int]:
    """Atomically write JSON to `path` and return (sha256_hex, byte_size)."""
    path.parent.mkdir(parents=True, exist_ok=True)
    serialized = json.dumps(payload, indent=2, ensure_ascii=False, sort_keys=False).encode("utf-8")
    digest = sha256_bytes(serialized)

    fd, tmp_name = tempfile.mkstemp(dir=path.parent, prefix=f".{path.name}.", suffix=".tmp")
    try:
        with os.fdopen(fd, "wb") as handle:
            handle.write(serialized)
            handle.flush()
            os.fsync(handle.fileno())
        os.replace(tmp_name, path)
    except Exception:
        if os.path.exists(tmp_name):
            os.unlink(tmp_name)
        raise

    return digest, len(serialized)


@dataclass(slots=True)
class SyncState:
    """Tracks incremental sync progress across scraper runs."""

    synced_pbp_game_ids: set[str] = field(default_factory=set)
    last_run_utc: str | None = None

    @classmethod
    def load(cls, path: Path) -> "SyncState":
        if not path.exists():
            return cls()
        raw = json.loads(path.read_text(encoding="utf-8"))
        return cls(
            synced_pbp_game_ids=set(raw.get("synced_pbp_game_ids", [])),
            last_run_utc=raw.get("last_run_utc"),
        )

    def save(self, path: Path) -> None:
        self.last_run_utc = utc_now_iso()
        write_json_atomic(
            path,
            {
                "last_run_utc": self.last_run_utc,
                "synced_pbp_game_ids": sorted(self.synced_pbp_game_ids),
            },
        )


@dataclass(slots=True)
class ManifestEntry:
    """Describes a single exported JSON file for downstream C# ingestion."""

    dataset: str
    relative_path: str
    record_count: int
    sha256: str
    size_bytes: int
    updated_utc: str


class ExportManifest:
    """Loads, updates, and writes `manifest.json` in the output directory."""

    def __init__(self, output_dir: Path, season: str) -> None:
        self.output_dir = output_dir
        self.season = season
        self.path = output_dir / "manifest.json"
        self.entries: dict[str, ManifestEntry] = {}
        self._load_existing()

    def _load_existing(self) -> None:
        if not self.path.exists():
            return
        try:
            raw = json.loads(self.path.read_text(encoding="utf-8"))
        except (OSError, ValueError):
            return
        for item in raw.get("files", []):
            rel = item.get("relative_path")
            if not rel:
                continue
            self.entries[rel] = ManifestEntry(
                dataset=item.get("dataset", "unknown"),
                relative_path=rel,
                record_count=int(item.get("record_count", 0)),
                sha256=str(item.get("sha256", "")),
                size_bytes=int(item.get("size_bytes", 0)),
                updated_utc=str(item.get("updated_utc", "")),
            )

    def record_file(
        self,
        dataset: str,
        file_path: Path,
        record_count: int,
        sha256: str,
        size_bytes: int,
    ) -> None:
        rel = file_path.relative_to(self.output_dir).as_posix()
        self.entries[rel] = ManifestEntry(
            dataset=dataset,
            relative_path=rel,
            record_count=record_count,
            sha256=sha256,
            size_bytes=size_bytes,
            updated_utc=utc_now_iso(),
        )

    def save(self) -> Path:
        payload = {
            "schema_version": SCHEMA_VERSION,
            "generated_utc": utc_now_iso(),
            "season": self.season,
            "files": [
                {
                    "dataset": entry.dataset,
                    "relative_path": entry.relative_path,
                    "record_count": entry.record_count,
                    "sha256": entry.sha256,
                    "size_bytes": entry.size_bytes,
                    "updated_utc": entry.updated_utc,
                }
                for entry in sorted(self.entries.values(), key=lambda e: e.relative_path)
            ],
        }
        write_json_atomic(self.path, payload)
        return self.path
