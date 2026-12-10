# ADR-0020: Typed CLI and Package-Operation Framework

Status: Accepted (2026-12-09)

## Context

Jarvis currently rejects raw shell commands and has no approved mechanism for package installation or PATH changes. Drafted Flutter executors exist, but they are not registered with the runtime host and must not be enabled until a controlled download/verification boundary exists.

The goal is to support a small set of useful system setup operations without giving the model command generation or arbitrary process execution.

## Decision

1. The language model may return only `tool_id` plus argument values from `config/tools.registry.json`.
2. Raw shell/PowerShell script arguments remain unavailable. `shell.run_powershell` stays disabled.
3. CLI/package operations use dedicated typed tools with fixed versions, fixed destinations, fixed hosts, fixed paths, and no free-form executable/script fields.
4. The first implementation shall be Flutter SDK setup:
   - `flutter.install_sdk`
   - `flutter.add_user_path`
5. Flutter download is allowed only through an explicit, approved controlled transport with:
   - HTTPS on port 443
   - exact official host and archive-path policy
   - redirects disabled
   - proxy disabled
   - SHA-256 verification
   - no elevated process
   - bounded archive size and entry count
   - staging outside the final directory
   - atomic final placement
   - reparse-point rejection
6. `flutter.add_user_path` is permitted only for the fixed current-user Flutter bin directory. It must not accept arbitrary PATH entries.
7. Every operation requires separate signed approval and independent verification.
8. `flutter.install_sdk` is verified independently by the installed directory, launcher, version file, hash state, and side-effect scope.
9. `flutter.add_user_path` is verified independently from the HKCU environment value and is not considered successful until the exact approved directory is present and no duplicate entry remains.
10. Package-manager operations such as winget install/remove will use separate typed tools after the Flutter slice is verified. They will not expose raw arguments, elevation flags, or arbitrary package sources.
11. The Flutter SDK install step has a bounded 15-minute execution deadline. Ordinary steps retain the existing one-minute execution default. Archive download, extraction, and hash verification must all complete inside that deadline.

## Consequences

- Jarvis can support useful setup workflows without becoming a shell-command generator.
- New CLI tools require registry entries, dedicated executors, authorization expectations, independent verification, tests, and UI approval descriptions.
- A package archive or package-manager source must be allowlisted explicitly.
- Flutter setup remains blocked if the controlled transport, archive identity, or independent verification cannot be established.

## Implementation sequence

1. Add executor and verification tests that fail before wiring.
2. Wire the two Flutter executors into the composition host.
3. Amend the controlled network transport for the one approved Flutter archive endpoint, or block execution when such an endpoint is not explicitly enabled.
4. Add independent PATH and Flutter installation collectors.
5. Run focused tests and manual owner-approval evidence.
6. Add further typed package operations only after this slice passes.
