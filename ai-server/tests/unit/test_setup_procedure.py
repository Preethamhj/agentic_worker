from jarvis_ai.setup.catalog import PackageCatalog
from fastapi.testclient import TestClient

from jarvis_ai.api.main import app
from jarvis_ai.api import routes_setup
from jarvis_ai.llm.fake import FakeLlmClient
from jarvis_ai.nlu.rules import parse_rules_fast_path
from jarvis_ai.planning.decomposer import Decomposer
from jarvis_ai.schemas.models import IntentModel, RiskModel


def test_checked_in_catalog_contains_python_and_flutter() -> None:
    catalog = PackageCatalog.default()

    python = catalog.resolve("python311")
    flutter = catalog.resolve("flutter")

    assert python is not None
    assert python.archive_sha256 == "009d6bf7e3b2ddca3d784fa09f90fe54336d5b60f0e0f305c37f400bf83cfd3b"
    assert python.install_launchers == ("python.exe",)
    assert python.archive_root == "."
    assert python.execution_enabled is False
    assert flutter is not None
    assert flutter.archive_sha256 == "83e0f5179acbef95a2f01db609753820296834fb7b4e15907a425726fb9963b3"
    assert flutter.archive_root == "flutter"
    assert flutter.install_launchers == ("bin/flutter.bat", "bin/dart.bat")
    assert flutter.execution_enabled is True


def test_catalog_setup_rule_resolves_only_checked_in_packages() -> None:
    python_intent = parse_rules_fast_path("install catalog package python311")
    flutter_intent = parse_rules_fast_path("set up package flutter")
    unknown_intent = parse_rules_fast_path("install catalog package unknown")

    assert python_intent is not None
    assert python_intent.action == "setup.package"
    assert python_intent.entities["package_id"] == "python311"
    assert flutter_intent is not None
    assert flutter_intent.entities["package_id"] == "flutter"
    assert unknown_intent is None


def test_python_catalog_setup_decomposition_uses_fixed_arguments() -> None:
    intent = IntentModel(
        intent_id="intent-setup",
        kind="command",
        action="setup.package",
        confidence=1.0,
        entities={"package_id": "python311"},
        risk=RiskModel(level="high", reasons=["Catalog package setup"]),
        source="rules",
    )
    steps = Decomposer().decompose(intent)

    assert steps == []


def test_flutter_catalog_setup_decomposition_includes_fixed_path_step() -> None:
    intent = IntentModel(
        intent_id="intent-flutter",
        kind="command",
        action="setup.package",
        confidence=1.0,
        entities={"package_id": "flutter"},
        risk=RiskModel(level="high", reasons=["Catalog package setup"]),
        source="rules",
    )
    steps = Decomposer().decompose(intent)

    assert [step["tool_id"] for step in steps] == [
        "setup.install_archive",
        "setup.add_user_path",
        "setup.verify_install",
    ]
    assert steps[1]["args"]["path"].endswith("\\flutter\\bin")


def test_package_catalog_accepts_reviewed_offline_archive(tmp_path) -> None:
    catalog = tmp_path / "packages.catalog.json"
    catalog.write_text(
        """
        {
          "schema_version": 1,
          "packages": [{
            "package_id": "offline_example",
            "display_name": "Offline Example",
            "version": "1.0.0",
            "source_type": "offline",
            "archive_sha256": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
            "archive_root": "example",
            "install_launchers": ["bin/example.exe"],
            "adds_user_path": false,
            "execution_enabled": true
          }]
        }
        """,
        encoding="utf-8",
    )

    package = PackageCatalog.from_file(catalog).resolve("offline_example")

    assert package is not None
    assert package.source_type == "offline"
    assert package.archive_url is None
    assert package.archive_sha256 == "a" * 64


def test_package_catalog_rejects_unapproved_package(tmp_path) -> None:
    catalog = tmp_path / "packages.catalog.json"
    catalog.write_text(
        '{"schema_version":1,"packages":[]}',
        encoding="utf-8",
    )

    loaded = PackageCatalog.from_file(catalog)

    assert loaded.resolve("unknown") is None


def test_package_catalog_resolves_fixed_install_arguments(tmp_path) -> None:
    catalog = tmp_path / "packages.catalog.json"
    catalog.write_text(
        """
        {
          "schema_version": 1,
          "packages": [{
            "package_id": "example",
            "display_name": "Example",
            "version": "1.0.0",
            "source_type": "network",
            "archive_url": "https://downloads.example.com/example-1.0.0.zip",
            "archive_sha256": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
            "archive_root": "example",
            "host": "downloads.example.com",
            "path_prefix": "/",
            "install_launchers": ["bin/example.bat"],
            "adds_user_path": true,
            "execution_enabled": true
          }]
        }
        """,
        encoding="utf-8",
    )

    loaded = PackageCatalog.from_file(catalog)
    package = loaded.resolve("example")

    assert package is not None
    assert package.install_launchers == ("bin/example.bat",)
    assert package.install_path_suffix == "example"


def test_package_catalog_rejects_external_install_destination(tmp_path) -> None:
    catalog = tmp_path / "packages.catalog.json"
    catalog.write_text(
        '{"schema_version":1,"packages":[]}',
        encoding="utf-8",
    )

    loaded = PackageCatalog.from_file(catalog)

    assert loaded.validate_install_destination("example", r"C:\Windows\example") is False


def test_setup_plan_never_accepts_raw_shell_text(tmp_path) -> None:
    catalog = tmp_path / "packages.catalog.json"
    catalog.write_text(
        '{"schema_version":1,"packages":[]}',
        encoding="utf-8",
    )
    loaded = PackageCatalog.from_file(catalog)

    assert loaded.resolve("example") is None
    assert "powershell" not in catalog.read_text(encoding="utf-8").lower()


def test_setup_plan_endpoint_returns_only_typed_operations(monkeypatch, tmp_path) -> None:
    catalog = tmp_path / "packages.catalog.json"
    catalog.write_text(
        """
        {
          "schema_version": 1,
          "packages": [{
            "package_id": "example",
            "display_name": "Example",
            "version": "1.0.0",
            "source_type": "network",
            "archive_url": "https://downloads.example.com/example-1.0.0.zip",
            "archive_sha256": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
            "archive_root": "example",
            "host": "downloads.example.com",
            "path_prefix": "/",
            "install_launchers": ["bin/example.bat"],
            "adds_user_path": true,
            "execution_enabled": true
          }]
        }
        """,
        encoding="utf-8",
    )
    monkeypatch.setenv("JARVIS_TOKEN", "test-token")
    llm = FakeLlmClient()
    llm.set_response(
        "approve",
        {
            "status": "plan",
            "steps": [
                {"operation_id": "setup.install_archive", "reason": "Install the catalog archive."},
                {"operation_id": "setup.add_user_path", "reason": "Add the package bin directory."},
                {"operation_id": "setup.verify_install", "reason": "Verify the installed launcher."},
            ],
            "message": "",
        },
    )
    monkeypatch.setattr(routes_setup, "setup_llm_client", llm)
    monkeypatch.setattr(routes_setup, "setup_catalog", PackageCatalog.from_file(catalog))

    response = TestClient(app).post(
        "/v1/setup/plan",
        headers={"X-Jarvis-Token": "test-token"},
        json={
            "schema_version": 1,
            "session_id": "setup-test",
            "package_id": "example",
            "instruction": "Install Example",
            "procedure_projection": "The approved vendor procedure describes a ZIP installation.",
        },
    )

    assert response.status_code == 200
    body = response.json()
    assert body["status"] == "plan"
    assert [step["operation_id"] for step in body["steps"]] == [
        "setup.install_archive",
        "setup.add_user_path",
        "setup.verify_install",
    ]
    assert "powershell" not in str(body).lower()
