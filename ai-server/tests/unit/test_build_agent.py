from fastapi.testclient import TestClient

from jarvis_ai.api.main import app
from jarvis_ai.llm.fake import FakeLlmClient
from jarvis_ai.api import routes_plan


def test_build_request_returns_only_typed_static_file_steps(monkeypatch) -> None:
    llm = FakeLlmClient()
    llm.set_response(
        "build",
        {
            "status": "plan",
            "project_id": "portfolio",
            "entry_file": "index.html",
            "files": [
                {"relative_path": "index.html", "content": "<html><body>Hello</body></html>"},
                {"relative_path": "styles.css", "content": "body { color: navy; }"},
            ],
            "message": "",
        },
    )
    monkeypatch.setenv("JARVIS_TOKEN", "test-token")
    monkeypatch.setattr(routes_plan, "build_llm_client", llm)

    response = TestClient(app).post(
        "/v1/plan",
        headers={"X-Jarvis-Token": "test-token"},
        json={
            "schema_version": 1,
            "session_id": "build-test",
            "text": "build a portfolio website",
            "locale": "en-US",
        },
    )

    assert response.status_code == 200
    body = response.json()
    assert body["status"] == "ok"
    assert [step["tool_call"]["tool_id"] for step in body["steps"]] == [
        "build.write_file",
        "build.write_file",
        "build.verify_static",
    ]
    assert "powershell" not in str(body).lower()


def test_todo_focus_request_builds_react_python_application(monkeypatch) -> None:
    monkeypatch.setenv("JARVIS_TOKEN", "test-token")

    response = TestClient(app).post(
        "/v1/plan",
        headers={"X-Jarvis-Token": "test-token"},
        json={
            "schema_version": 1,
            "session_id": "todo-build-test",
            "text": "build a simple todo and focus timer applications in web using the python and react",
            "locale": "en-US",
        },
    )

    assert response.status_code == 200
    body = response.json()
    assert body["status"] == "ok"
    tool_ids = [step["tool_call"]["tool_id"] for step in body["steps"]]
    assert tool_ids[-1] == "build.verify_static"
    paths = [
        step["tool_call"]["args"]["relative_path"]
        for step in body["steps"]
        if step["tool_call"]["tool_id"] == "build.write_file"
    ]
    assert {"index.html", "styles.css", "app.js", "app.py"} == set(paths)


def test_react_python_request_builds_vite_and_fastapi_scaffold(monkeypatch) -> None:
    monkeypatch.setenv("JARVIS_TOKEN", "test-token")

    response = TestClient(app).post(
        "/v1/plan",
        headers={"X-Jarvis-Token": "test-token"},
        json={
            "schema_version": 1,
            "session_id": "react-python-test",
            "text": "build a website using React, Node.js, Vite and Python FastAPI",
            "locale": "en-US",
        },
    )

    assert response.status_code == 200
    body = response.json()
    assert body["status"] == "ok"
    paths = [
        step["tool_call"]["args"]["relative_path"]
        for step in body["steps"]
        if step["tool_call"]["tool_id"] == "build.write_file"
    ]
    assert {
        "package.json",
        "vite.config.js",
        "index.html",
        "src/main.jsx",
        "src/App.jsx",
        "src/styles.css",
        "server.py",
        "requirements.txt",
    } == set(paths)
