# Manual setup-package test

## Package entries

The checked-in catalog contains:

- `flutter`: Flutter stable 3.50.3, executable download setup, SHA-256 pinned.
- `python311`: Python 3.11.9 embeddable ZIP, catalog planning metadata only.

Python live download is intentionally disabled because the current C# external-network policy allows the controlled Google transport exception, not arbitrary `python.org` downloads. Its entry can be planned in the UI but cannot execute.

## Start Jarvis

The repository currently contains a local `global.json` pin that requires SDK 10.0.400. If the installed SDK is 10.0.300, start from outside the repository so SDK resolution does not enter the repository pin:

```powershell
Set-Location C:\Temp
dotnet run --project "C:\Users\ASUS\Desktop\agentic worker\windows-host\src\Jarvis.UI\Jarvis.UI.csproj"
```

Do not stop or kill unrelated processes.

## Test Flutter planning and disclosure

1. Open Jarvis and select the Browser tab.
2. Open the official Flutter install page:
   `https://docs.flutter.dev/install/manual`
3. Wait for the page to finish loading.
4. Open the Setup Procedure tab.
5. Enter package ID `flutter`.
6. Enter instruction `Install this package according to the reviewed Windows manual procedure`.
7. Select `Review typed plan`.
8. Approve the exact page-disclosure prompt.
9. Confirm the response contains only typed operation IDs:
   - `setup.install_archive`
   - `setup.add_user_path`
   - `setup.verify_install`

No install has happened at this stage.

## Execute Flutter

1. Select `Execute reviewed plan`.
2. Approve the setup execution confirmation.
3. Approve each signed per-step dialog.
4. Allow the download and extraction to finish.
5. Do not cancel or close the UI while the archive is active.

Expected fixed location:

```text
%LOCALAPPDATA%\Jarvis\Tools\flutter
```

Expected PATH entry:

```text
%LOCALAPPDATA%\Jarvis\Tools\flutter\bin
```

Open a new terminal and verify:

```powershell
& "$env:LOCALAPPDATA\Jarvis\Tools\flutter\bin\flutter.bat" --version
flutter --version
dart --version
```

The PATH command may fail in an existing terminal. It must be tested in a new terminal after the PATH update.

## Test Python planning-only behavior

1. Open the official Python download page:
   `https://www.python.org/downloads/release/python-3119/`
2. Wait for it to finish loading.
3. Open Setup Procedure.
4. Enter package ID `python311`.
5. Enter a setup instruction.
6. Review the typed plan.

Expected result:

- The package is recognized.
- The response says live execution is not network-approved.
- No archive is downloaded.
- No Python files or PATH entries are changed.

## Stop conditions

Stop and report the screenshot/output if:

- A typed plan contains a command or shell script.
- An approval dialog proposes a path outside `%LOCALAPPDATA%\Jarvis\Tools`.
- A download URL differs from the pinned catalog URL.
- Flutter verification reports a missing launcher or reparse point.
- PATH verification reports a duplicate or missing bin entry.
- Python execution is offered instead of the planning-only refusal.
