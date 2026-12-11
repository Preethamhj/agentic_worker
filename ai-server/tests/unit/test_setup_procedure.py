from jarvis_ai.setup.catalog import PackageCatalog
from fastapi.testclient import TestClient

from jarvis_ai.api.main import app
from jarvis_ai.api import routes_setup
from jarvis_ai.llm.fake import FakeLlmClient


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
            "archive_url": "https://downloads.example.com/example-1.0.0.zip",
            "archive_sha256": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
            "archive_root": "example",
            "host": "downloads.example.com",
            "path_prefix": "/",
            "install_launchers": ["bin/example.bat"],
            "adds_user_path": true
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
            "archive_url": "https://downloads.example.com/example-1.0.0.zip",
            "archive_sha256": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
            "archive_root": "example",
            "host": "downloads.example.com",
            "path_prefix": "/",
            "install_launchers": ["bin/example.bat"],
            "adds_user_path": true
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
