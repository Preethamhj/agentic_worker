import json
import re
from dataclasses import dataclass
from pathlib import Path
from typing import Any
from urllib.parse import urlsplit


@dataclass(frozen=True)
class SetupPackage:
    package_id: str
    display_name: str
    version: str
    source_type: str
    archive_url: str | None
    archive_sha256: str
    archive_root: str
    host: str
    path_prefix: str
    install_launchers: tuple[str, ...]
    adds_user_path: bool
    execution_enabled: bool

    @property
    def install_path_suffix(self) -> str:
        return self.package_id


class PackageCatalog:
    PACKAGE_ID = re.compile(r"\A[a-z0-9](?:[a-z0-9_-]{0,62}[a-z0-9])?\Z")
    SHA256 = re.compile(r"\A[0-9a-fA-F]{64}\Z")

    def __init__(self, packages: dict[str, SetupPackage]) -> None:
        self._packages = packages

    @classmethod
    def from_file(cls, catalog_path: str | Path) -> "PackageCatalog":
        path = Path(catalog_path)
        data: dict[str, Any] = json.loads(path.read_text(encoding="utf-8"))
        if data.get("schema_version") != 1 or not isinstance(data.get("packages"), list):
            raise ValueError("Invalid package catalog schema.")

        packages: dict[str, SetupPackage] = {}
        for raw in data["packages"]:
            if not isinstance(raw, dict):
                raise ValueError("Package catalog entries must be objects.")
            package = cls._parse_package(raw)
            packages[package.package_id] = package
        return cls(packages)

    @classmethod
    def default(cls) -> "PackageCatalog":
        return cls.from_file(
            Path(__file__).resolve().parents[4] / "config" / "packages.catalog.json"
        )

    @classmethod
    def _parse_package(cls, raw: dict[str, Any]) -> SetupPackage:
        package_id = cls._required_string(raw, "package_id")
        if not cls.PACKAGE_ID.fullmatch(package_id):
            raise ValueError("Package ID must be lowercase alphanumeric and may contain - or _.")

        source_type = cls._required_string(raw, "source_type")
        if source_type not in {"network", "offline"}:
            raise ValueError("Catalog source_type must be network or offline.")
        archive_url: str | None = None
        host = ""
        path_prefix = ""
        if source_type == "network":
            archive_url = cls._required_string(raw, "archive_url")
            parsed = urlsplit(archive_url)
            host = cls._required_string(raw, "host")
            if (
                parsed.scheme.lower() != "https"
                or parsed.port not in (None, 443)
                or parsed.username is not None
                or parsed.password is not None
                or parsed.query
                or parsed.fragment
                or parsed.hostname != host
            ):
                raise ValueError("Catalog archive URL must be a credential-free HTTPS URL on its fixed host.")

            path_prefix = cls._required_string(raw, "path_prefix")
            if not path_prefix.startswith("/") or "//" in path_prefix:
                raise ValueError("Catalog path_prefix must be an absolute URL path.")

        sha256 = cls._required_string(raw, "archive_sha256")
        if not cls.SHA256.fullmatch(sha256):
            raise ValueError("Catalog archive SHA-256 must contain exactly 64 hex characters.")

        archive_root = cls._required_string(raw, "archive_root")
        if archive_root in {".."} or "/" in archive_root or "\\" in archive_root:
            raise ValueError("Catalog archive_root must be a safe relative directory name.")

        launchers_raw = raw.get("install_launchers")
        if not isinstance(launchers_raw, list) or not launchers_raw:
            raise ValueError("Catalog install_launchers must be a non-empty list.")
        launchers: list[str] = []
        for launcher in launchers_raw:
            if not isinstance(launcher, str) or cls._unsafe_relative_path(launcher):
                raise ValueError("Catalog launchers must be safe relative paths.")
            launchers.append(launcher)

        adds_user_path = raw.get("adds_user_path")
        if not isinstance(adds_user_path, bool):
            raise ValueError("Catalog adds_user_path must be a boolean.")
        execution_enabled = raw.get("execution_enabled")
        if not isinstance(execution_enabled, bool):
            raise ValueError("Catalog execution_enabled must be a boolean.")

        return SetupPackage(
            package_id=package_id,
            display_name=cls._required_string(raw, "display_name"),
            version=cls._required_string(raw, "version"),
            source_type=source_type,
            archive_url=archive_url,
            archive_sha256=sha256.lower(),
            archive_root=archive_root,
            host=host,
            path_prefix=path_prefix,
            install_launchers=tuple(launchers),
            adds_user_path=adds_user_path,
            execution_enabled=execution_enabled,
        )

    @staticmethod
    def _required_string(raw: dict[str, Any], name: str) -> str:
        value = raw.get(name)
        if not isinstance(value, str) or not value.strip():
            raise ValueError(f"Catalog field '{name}' must be a non-empty string.")
        return value.strip()

    @staticmethod
    def _unsafe_relative_path(value: str) -> bool:
        normalized = value.replace("\\", "/")
        parts = normalized.split("/")
        return (
            not normalized
            or normalized.startswith("/")
            or ":" in normalized
            or any(part in {"", ".", ".."} for part in parts)
        )

    def resolve(self, package_id: str) -> SetupPackage | None:
        return self._packages.get(package_id)

    def validate_install_destination(self, package_id: str, destination: str) -> bool:
        package = self.resolve(package_id)
        if package is None:
            return False
        normalized = destination.replace("\\", "/")
        return normalized.startswith("Jarvis/Tools/") and not any(
            part in {"", ".", ".."} for part in normalized.split("/")
        )
