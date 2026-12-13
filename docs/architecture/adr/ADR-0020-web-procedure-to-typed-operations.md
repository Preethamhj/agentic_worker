# ADR-0020: Web Procedure Discovery to Typed Operations

Status: Accepted for initial implementation (2026-12-11)

## Context

Jarvis may need to help users install software or configure a developer tool. Package procedures change over time, so a permanent vendor-specific implementation or prompt-only shell command is not sufficient. Raw web instructions and model-generated shell commands are untrusted and must not become executable code.

## Decision

1. Official vendor procedures may be discovered through the user-operated WebView2 browser.
2. Before page-derived procedure content is sent to the local model, the user reviews the exact bounded projection and approves disclosure.
3. The model may return only a validated structured setup plan. It never returns executable PowerShell, CMD, shell scripts, or arbitrary process arguments.
4. Jarvis maps a validated plan into registered `tool_id` operations from `config/tools.registry.json`.
5. Every operation is independently allowlisted. The registry defines the package family, fixed install root, allowed hosts, allowed paths, required arguments, and verification checks.
6. Installation artifacts are placed only inside the package's approved root beneath the current user's `%LOCALAPPDATA%\Jarvis\Tools\<package-id>` directory.
7. Arbitrary absolute destinations outside that root are rejected.
8. Downloads require HTTPS, port 443, an exact allowlisted host and path pattern, redirects disabled, proxy disabled, archive-size limits, SHA-256 verification, staging, reparse-point rejection, and atomic final placement.
9. Environment, registry, and service changes use separate typed operations. User PATH additions are restricted to the approved package `bin` directory and require independent verification.
10. Administrator/elevation operations remain unavailable. The system never exposes elevation flags or a generic process-start operation.
11. Every operation requires signed, expiring, single-use authorization and user approval of canonical arguments.
12. Independent verification must inspect resulting OS state. Receipt text, exit code, and in-process checks are not evidence.
13. Missing, conflicting, credential-bearing, ambiguous, or prompt-injected instructions fail closed and require clarification.
14. The user can choose to execute only individual approved operations. The system does not silently continue after denial or failure.
15. Package-specific implementation files are prohibited unless the package is added to an approved package catalog with tests and verification collectors.

## Proposed typed operation classes

- `setup.install_archive`
- `setup.add_user_path`
- `setup.verify_install`
- `setup.run_registered_command`

`setup.run_registered_command` is a compatibility type only for operations that can be expressed as a fixed allowlist entry. It must contain no command string or script field; instead it uses a package-id and operation-id that resolves to a maintained, signed implementation.

## Consequences

- Web procedure discovery becomes possible without granting arbitrary command execution.
- Vendor documentation changes can update a reviewed procedure, but do not change the safety boundary.
- Exact download integrity and result state remain mandatory.
- Initial implementation requires a package catalog, structured setup schemas, plan validation, and dedicated executors.

## Environment setup amendment

Status: Proposed

Package installation is generalized through a reviewed catalog entry, not through
vendor-specific model behavior or arbitrary commands. Future package families
must declare an installer kind, fixed install root, launchers, network/source
policy, checksum, PATH behavior and independent verification collectors.

The initial implementation boundary remains:

- ZIP archives use `setup.install_archive`.
- Full installers may be added only as a separate typed operation.
- Download hosts and offline artifact paths require exact catalog approval.
- Every operation remains separately approved and signed.
- Every executor consumes its authorization exactly once.
- Independent verification remains authoritative and may not read executor output.
