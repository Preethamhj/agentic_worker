---
phase: 12
title: Environment setup and coding-agent foundation
status: in-progress
---

# Phase 12: Environment setup and coding-agent foundation

## Summary

This phase prepares Jarvis to install reviewed development environments and,
later, run a bounded coding agent. Raw model commands remain prohibited.

The first safety repair adds the Jarvis Tools root to the safety-policy path
boundary and makes setup executors consume their signed, single-use
authorization records.

## Files changed

- `config/safety.policy.json`
- `windows-host/src/Jarvis.Safety/PathPolicy.cs`
- `windows-host/src/Jarvis.Composition/JarvisSessionFactory.cs`
- `windows-host/src/Jarvis.Tools/SetupPackageInstallerExecutor.cs`
- `windows-host/src/Jarvis.Tools/SetupPackagePathExecutors.cs`
- `windows-host/tests/Jarvis.Safety.Tests/PathPolicyTests.cs`
- `docs/architecture/adr/ADR-0020-web-procedure-to-typed-operations.md`
- `docs/STATUS.md`

## Architectural decisions

- Package installation remains package-catalog based.
- Download URLs remain exact, HTTPS, port 443, redirect-disabled and
  SHA-256-pinned.
- Offline installers may be introduced only through a reviewed catalog entry
  and a user-supplied artifact.
- Setup operations remain in a fixed `%LOCALAPPDATA%\Jarvis\Tools\<package-id>`
  root.
- Setup executors consume the signed authorization before changing the host.
- Independent verification remains separate from `ExecutionReceipt` output.
- A coding agent must use typed file/build/run operations and workspace
  isolation; a generic shell or PowerShell operation is not acceptable.

## Offline setup foundation

- Added `source_type` to package catalog entries: `network` or `offline`.
- Added cataloged support for offline archives with a fixed SHA-256.
- Added the typed `setup.install_offline_archive` registry operation.
- The operation accepts the user-supplied archive path, verifies SHA-256,
  extracts beneath the approved staging root, rejects unsafe paths, checks
  fixed launcher files, and atomically moves the package into place.
- SafetyGate validates the user-supplied archive path before authorization.
- The executor consumes the signed authorization once.
- Independent verification recognizes the offline package install destination.

## Test results

Tests were not run in this session because no shell execution tool was
available to the implementation agent.

Exact focused commands:

```powershell
dotnet test windows-host\tests\Jarvis.Safety.Tests\Jarvis.Safety.Tests.csproj -c Release --no-restore --disable-build-servers -m:1
dotnet test windows-host\tests\Jarvis.Tools.Tests\Jarvis.Tools.Tests.csproj -c Release --no-restore --disable-build-servers -m:1
python -m pytest ai-server\tests\unit\test_setup_procedure.py -v
```

## Known limitations

- Flutter and the current Python 3.11 embeddable package remain the only
  reviewed catalog entries.
- Node.js and full Python installers are not added because their verified
  URLs and SHA-256 hashes were not supplied or verified.
- The coding-agent UI and typed build/run operations are not implemented.
- Live downloads and real installer execution are not verified.
