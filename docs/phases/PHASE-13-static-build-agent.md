# Phase 13: Static Build Agent

## Summary

Added the initial Build Agent foundation for bounded static website generation.
Ollama can produce validated HTML, CSS, and JavaScript file content, while the
Windows host writes files through signed typed operations in an isolated
`%LOCALAPPDATA%\Jarvis\Build\jarvis-site` workspace.

## Files changed

- `ai-server/src/jarvis_ai/api/routes_plan.py`
- `ai-server/src/jarvis_ai/schemas/models.py`
- `ai-server/src/jarvis_ai/planning/decomposer.py`
- `ai-server/tests/unit/test_build_agent.py`
- `config/tools.registry.json`
- `config/safety.policy.json`
- `windows-host/src/Jarvis.Tools/StaticBuildExecutor.cs`
- `windows-host/src/Jarvis.Tools/StaticBuildVerifyExecutor.cs`
- `windows-host/src/Jarvis.Composition/JarvisSessionFactory.cs`
- `windows-host/src/Jarvis.Safety/AuthorizationService.cs`
- `windows-host/src/Jarvis.Verification/VerificationEngine.cs`
- `windows-host/src/Jarvis.UI/MainWindow.xaml`
- `windows-host/src/Jarvis.UI/MainWindow.xaml.cs`
- `windows-host/src/Jarvis.UI/MainWindowViewModel.cs`
- `windows-host/src/Jarvis.UI/BrowserWorkspace.xaml.cs`
- `windows-host/tests/Jarvis.Tools.Tests/BuildAgentTests.cs`
- `windows-host/tests/Jarvis.UI.Tests/MainWindowViewModelTests.cs`
- `docs/architecture/adr/ADR-0021-static-build-agent.md`

## Test commands

```powershell
python -m pytest ai-server\tests\unit\test_build_agent.py -v
dotnet test windows-host\tests\Jarvis.Tools.Tests\Jarvis.Tools.Tests.csproj -c Release --no-restore --disable-build-servers -m:1
dotnet test windows-host\tests\Jarvis.UI.Tests\Jarvis.UI.Tests.csproj -c Release --no-restore --disable-build-servers -m:1
dotnet test windows-host\tests\Jarvis.Verification.Tests\Jarvis.Verification.Tests.csproj -c Release --no-restore --disable-build-servers -m:1
.\scripts\check-all.ps1
```

## Known limitations

- Static HTML/CSS/JavaScript only.
- The entry file is fixed at `index.html`.
- Preview is local file preview, not a development-server run.
- React, Node.js servers, databases, package installation, and desktop app
  builds remain future work.

## 2026-12-13 compile fix

- Fixed `IsSafeProjectId` in `StaticBuildExecutor.cs`. The C# pattern form
mistakenly compared characters using constant-pattern syntax; it now uses
explicit range comparisons and `All`.
- The exact UI rerun command remains:

```powershell
& "${env:ProgramFiles(x86)}\dotnet\dotnet.exe" run --project windows-host\src\Jarvis.UI\Jarvis.UI.csproj
```

## 2026-12-13 todo and focus timer build

- Added a deterministic React/Python plan for Todo and focus-timer requests.
- Generated files include `index.html`, `styles.css`, `app.js`, and `app.py`.
- The React UI uses local component state and browser storage. The Python file
provides a loopback-only standard-library preview server.
- Removed "static website" wording from the Build Agent UI and renamed the
primary action to "Build application".
- The build button is disabled while `IsRunning` is true.

## 2026-12-13 local preview fix

- Preview no longer uses `file://`, which is blocked by the browser navigation
  policy.
- The Browser tab now starts a loopback-only `TcpListener` on
  `127.0.0.1:8001` and serves files from the approved
  `%LOCALAPPDATA%\Jarvis\Build\<project-id>` directory.
- Only GET requests are served, paths are revalidated beneath the project root,
  and unrelated directories/files are not exposed.
- The preview server stops when the Browser workspace unloads.

## 2026-12-13 verification blocker fix

- Fixed `BeginStepAsync` for `build.write_file` to derive the full target path
  beneath `%LOCALAPPDATA%\Jarvis\Build\<project-id>`.
- Updated `SnapshotService` so an authorized build target is allowed when its
  project root does not exist at the beginning of the step.
- Updated verification retries to retain authorization validity for the same
  nonce and allow fresh evidence collection instead of replaying the
  authorization lifecycle transition.
- Added a snapshot regression test for a missing build watch scope.

## 2026-12-13 existing-file replacement fix

- The latest verification failure occurred because `index.html` already existed
  and was replaced by the next build. Snapshot detection correctly saw a
  metadata change, but classified every modification as unauthorized.
- For `build.write_file`, modification of the exact signed output path is now
  an authorized replacement. Modifications outside that exact path remain
  unauthorized side effects.
- Added a project-ID regression test for `jarvis-site`.

## 2026-12-13 multiple agent sessions

- Removed the global one-task guard from `RunPromptAsync`.
- Added an independent `AgentSessionViewModel` for each prompt session.
- Each run now owns a separate cancellation token source and session ID.
- Added a Sessions tab showing session status, prompt, result, and error.
- Added a Cancel All action for active sessions.
- Added a UI regression test for two prompts running concurrently.
- Execution remains sequential inside each orchestration host; session
  isolation does not weaken approval or signed authorization.

## 2026-12-13 React, Vite, Node.js and Python scaffold

- Added a deterministic React/Vite + Python/FastAPI source scaffold plan.
- Generated files include `package.json`, `vite.config.js`, `index.html`,
  `src/main.jsx`, `src/App.jsx`, `src/styles.css`, `server.py`, and
  `requirements.txt`.
- The current preview still serves the verified static entry file. Node package
  installation, Vite compilation, npm scripts and Python environment execution
  are not available until reviewed offline runtimes are cataloged.
- The UI now explains this limit instead of presenting framework source as a
  running application.
