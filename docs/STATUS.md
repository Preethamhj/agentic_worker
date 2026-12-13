# Jarvis status

Updated 2026-12-04. Local `master` contains merge `8f86c7d` of `ui-redesign` at `029e5fa` with the previous `origin/master` at `105eb3d`; the merge tree exactly matched `ui-redesign` before this status update. Publishing and CI for the updated `master` are not yet verified. The latest recorded CI evidence remains run 126 for `release-prep`.
The `eval-paper-v1` tag remains frozen at `7b5b7e88de868e22c1e8f04d4f5de178bb807c66`. No tags were created, moved, or deleted.

## Single-agent benchmark baseline

On 2026-12-09, a planning-only benchmark harness was added at `scripts/benchmark-single-agent.ps1` with the 30-prompt matrix at `scripts/single-agent-benchmark-prompts.json`. The protocol and initial live-pilot summary are in `docs/research/SINGLE-AGENT-BASELINE.md`. One warm-model repetition passed 25/30 prompt expectations; median `/v1/plan` latency was 1.360 seconds, mean 6.377 seconds, and p95 24.367 seconds. This pilot is not a statistically stable effectiveness claim and does not include approval, execution, verification, reporting, or UI latency. Full gate and CI for this benchmark change are not checked.

## Web procedure framework

## 2026-12-13 user-friendly workspace UI

- Added left-side navigation and a session-card workspace.
- Added selected-session state and copy actions for session, task summary, and evidence.
- Prompt input now supports native paste/copy and Enter-to-submit.

## 2026-12-13 static build agent foundation

- Added a Build Agent tab and local static-build preview flow.
- Added typed `build.write_file` and `build.verify_static` operations.
- Added a validated Ollama static-web plan that may emit only HTML, CSS, and
  JavaScript file content with safe relative paths.
- Generated files are constrained to
  `%LOCALAPPDATA%\Jarvis\Build\jarvis-site`.
- Raw commands, arbitrary process arguments, package setup, and server launches
  remain prohibited.
- Tests and live builds are not yet run.
- React/Vite and Python/FastAPI source scaffolds are generated for framework
  requests, but Node.js and Python runtimes are not installed or launched by
  the Build Agent. npm/Vite/Python execution requires a later offline runtime
  catalog and typed process operation.
- Multiple in-UI agent sessions are now supported by independent prompt,
  cancellation, task-result, and session-ID state. A Sessions tab and Cancel
  All action have been added; real concurrent end-to-end execution is unverified.

## 2026-12-13 environment setup authorization repair

- Added a catalog `source_type` for `network` and `offline` package archives.
- Added typed `setup.install_offline_archive` support with user-supplied
  archive paths, catalog SHA-256 matching and fixed launcher verification.
- Added archive-path validation to SafetyGate and offline-install recognition
  to authorization and verification.

- Added `%LOCALAPPDATA%\Jarvis\Tools` to the maintained safety-policy roots.
- Added `PathPolicy.FromSafetyPolicyFile` and wired the composition host to load
  repository safety-policy roots.
- Setup archive, PATH and verification executors now consume their signed
  authorization records exactly once.
- ADR-0020 now records the future package-installer and coding-agent boundary:
  no raw model commands, exact catalog sources, fixed roots and independent
  verification.
- Work is in progress; Node.js and full Python catalog entries are not added
  without verified URLs and SHA-256 hashes.

Package-specific Flutter setup implementation has been removed. [ADR-0020](architecture/adr/ADR-0020-web-procedure-to-typed-operations.md) now proposes a package-neutral design: official web procedures are reviewed through the browser, converted into validated typed operations, constrained beneath the current user's Jarvis Tools root, approved and signed step by step, and independently verified. Raw model-generated commands remain forbidden.

## 2026-12-11 package-specific setup removal

- Removed Flutter-specific registry entries, Python rules/decomposer code, planner test, executor classes, download policy, Flutter authorization/verifier branches, timeout special case, and network allowlist exception.
- Removed the package-specific network and test references.
- The active C# and Python sources contain no Flutter or Flutter-SDK implementation symbols.
- Release solution build passed with 0 warnings and 0 errors.
- NLU rule tests passed 13/13.
- Planner error tests passed 12/12.
- Core tests passed 75/75.
- Browser discovery and typed setup-plan execution are not implemented yet; no arbitrary command or vendor procedure is currently executable.

## 2026-12-11 package-neutral setup implementation

- Added `config/packages.catalog.json` and strict Python/C# catalog loaders.
- Added typed tools `setup.install_archive`, `setup.add_user_path`, and `setup.verify_install`.
- Added authenticated `POST /v1/setup/plan`, which returns typed operation IDs and never returns shell text or arbitrary arguments.
- Added C# setup catalog, archive, PATH, verification, DTO, API-client, and shared-session plumbing.
- Package catalog is currently empty; no package can be installed until a reviewed catalog entry and independent package tests exist.
- Release solution build passed with 0 warnings and 0 errors.
- Setup and planning Python tests passed 30 tests.
- Tools tests passed 16/16.
- Safety tests passed 132/132.
- UI tests passed 154/154.
- Verification suite: 132 passed, 2 real-scheduler tests skipped, 1 environment-specific Notepad resolution test failed.
- Live WebView2 procedure discovery, catalog management UI, real download, archive extraction, and desktop PATH mutation are not implemented or verified.

## 2026-12-11 Python and Flutter catalog entries

- Added `python311`: Python 3.11.9 embeddable ZIP, SHA-256 `009d6bf7e3b2ddca3d784fa09f90fe54336d5b60f0e0f305c37f400bf83cfd3b`, planning-only due to the external-network boundary.
- Added `flutter`: Flutter stable 3.50.3, SHA-256 `83e0f5179acbef95a2f01db609753820296834fb7b4e15907a425726fb9963b3`, executable only through the existing approved Google Storage transport.
- Added catalog `execution_enabled` so planning-only and executable entries are distinguishable.
- Added setup execution from the browser workspace through the existing approval, signed authorization, orchestrator, and independent verifier path.
- Python and Flutter catalog tests, setup decomposer tests, and UI execution tests pass.
- A live owner-run is not performed.
- Manual instructions are in [SETUP-PACKAGE-MANUAL.md](SETUP-PACKAGE-MANUAL.md).

## 2026-12-11 browser setup planning UI

- Added a Setup Procedure tab to the existing browser workspace.
- The tab captures the current page, requires exact disclosure approval, and sends package ID/instruction/projection through the setup planning API.
- It displays only typed setup operation IDs and reasons. It does not execute an operation, run a command, or expose page URLs.
- Added MainWindowViewModel setup planning and session plumbing.
- Added a UI viewmodel regression test.
- Python setup and browser route tests: 25 passed.
- UI tests: 155 passed.
- Tools tests: 16 passed.
- Safety tests: 135 passed.
- Release solution build: 0 warnings, 0 errors.
- Live WebView2 setup disclosure, real package execution, approval dialogs, and independent setup verification remain unverified.

## 2026-12-09 test continuation

- Benchmark dry-run and prompt-matrix validation passed.
- Evaluation Python tests: 12 passed.
- AI-server Python tests: 170 passed, 30 live-model tests skipped, 5 dependency deprecation warnings.
- AI-server strict mypy: 30 source files passed.
- Python Ruff passed for `ai-server/src`, `ai-server/tests`, and `eval`.
- Non-RealScheduler .NET tests: Architecture 10, Contracts 47, Core 75, E2E 207 passed with 2 live tests skipped, but the E2E project had 2 failures for F7/F8 search fault cases. Safety 132, Tools 11, Verification 122, and UI 154 passed. The F7/F8 failures are the already-recorded result-integrity finding; no verifier or test was weakened.
- `dotnet format --verify-no-changes --no-restore` reported existing whitespace violations in `Jarvis.Tools/TaskScheduleReminderExecutor.cs` and `Jarvis.UI/BrowserWorkspace.xaml.cs`; they were not changed during this session.
- CI: not checked.

## Latest verified gate

`scripts/check-all.ps1`: **passed**, ending with `ALL CHECKS PASSED SUCCESSFULLY!`; .NET SDK reported by the gate: `10.0.300`.
Release build: 0 warnings, 0 errors.
Non-RealScheduler Release solution tests: Architecture 10, Contracts 47, Core 61, E2E 134, Safety 118, Tools 11, Verification 85, UI 23; **489 passed, 0 failed, 0 skipped**.
RealScheduler category: Verification **13 passed, 0 failed, 0 skipped**. Combined C# total: **502 passed, 0 failed, 0 skipped**.
AI-server Python: **121 passed**, 4 dependency deprecation warnings. Evaluation Python: **12 passed**. Ruff and mypy passed for both areas; .NET format verification passed.
Full gate log: `%TEMP%\jarvis-release-prep-check-all.log`. CI run 126 passed for commit `c79a78678688fdb4afd45d248c8f689c9fa4d4f3`: https://github.com/Preethamhj/agentic_worker/actions/runs/42085040711.

## Release preparation completed

H0–H4 are committed and pushed on `release-prep`: updated README, MIT license and SECURITY policy, tracked-file and ignore-rule hygiene changes, reproducibility guide with raw metadata disclosure, and merge/PR/tag preparation in `docs/RELEASE-PREP.md`.
H2 found no credential-like literals, private key markers, GitHub token patterns, or AWS access-key patterns. Machine-specific `ASUS` path/user references were removed from tracked examples, fixture generation, and documentation; six remaining `C:\Users\test\...` matches are generic test inputs. `.gitignore` covers reports, logs, eval-sandbox, venvs, egg-info, bin, and obj.
The latest raw evaluation metadata records Windows `10.0.26300.0` and `dotnet_version` `10.0.9`; it does not record Python or Ollama model. Current config selects `qwen2.5:7b-instruct`, but that is not proof of the model loaded for the recorded run.

## Findings and open work

- 2026-11-11 page-aware automation request: owner requested arbitrary page inspection and dynamic link opening, with approval for form filling and booking. Existing snapshot includes unrestricted text, labels and URLs, so sending it to Ollama cannot establish the existing prohibition on disclosure of passwords and tokens. No page-disclosure or link-execution code was implemented; a credential-safe disclosure design and the existing per-disclosure and per-action authorization requirements remain blockers.
- 2026-11-11 browser-chat diagnosis: the chat sends only the latest user message to the search-only planner; page content, current address and previous turns are not sent. Page inspection and clicking links are not implemented. A local Ollama test initially produced `status=search` with the query in `message` and omitted `query`, failing schema validation after retries. The planner now requires the query field, includes explicit schema examples and explains its limitations on clarification; the UI also states the search-only scope. With the loaded configured model, the user's traditional-wear example produced the search query, while inspect and open-link examples produced clarification; this was a direct planner test, not a live UI/CDP/authorization test. The first 25-second attempt returned a timeout/unavailable response; the model was subsequently observed loaded. Browser UI tests: 105 passed. Full gate not run; CI: not checked.
- Browser chat steps 6-7: approved searches now run. `WebView2BrowserTab.SubmitSearchAsync` (CDP: single visible field required, revalidated, DOM.focus, select, Input.insertText, Enter) works only from the consumed signed query. `BrowserSearchVerifier` (Jarvis.Verification, via `IBrowserEvidenceSource` in Contracts) judges from the browser engine's own address before/after: VERIFIED only for a same-host navigation whose URL carries the signed query; unchanged address is FAILED; anything else ESCALATE. The existing `VerificationEngine` is untouched. Tests: verifier 8 passed, UI 105 passed; not tried on a real site (YouTube) and not run end-to-end in the app. Architecture tests: 10 passed after ADR-0016 amended the UI reference rule to allow Jarvis.Browser.Core (owner-approved); the UI no longer depends on Jarvis.Verification (opaque `BrowserBaseline`). Step 8 (live loopback/YouTube end-to-end) is NOT done: reported, not verified; manual steps are in the session reply. Verification tests 105 passed/2 skipped, Safety 124, UI 105. check-all.ps1 not run; CI: not checked.
- Browser chat steps 4-5: registered `browser.search` in `config/tools.registry.json` (medium risk, `query` 1-256 chars, no control chars, empty verification checks until step 7). `BrowserActionAuthority` (Jarvis.Composition) sends it through ToolPolicy, the approval dialog and a signed single-use AuthorizationRecord via `SafetyGate`; `ConsumeSearch` returns only the signed query. The chat shows "Approved and signed" and still executes nothing. Safety tests 124 passed; UI tests project builds with 0 warnings; no new tests for the authority, no live approval-dialog check. Steps 6-8 remain.
- Browser chat step 3: added `POST /v1/browser/plan` (typed `search`/`clarify` plan, Pydantic-validated, no page content sent) with C# DTO/ApiClient/session plumbing; the chat panel shows the planned search but executes nothing. Release build 0 warnings/0 errors, mypy clean; tests and a live Ollama call not run. Steps 4-8 remain.
- Browser chat step 2: the Inspect panel was replaced by a local chat panel (UI only; Release build 0 warnings/0 errors; UI tests not re-run). It does not call Ollama or act on pages. Steps 3-8 (Ollama planning, typed browser tools, approval and signed authorization, CDP executor, independent browser verifier, end-to-end tests) are not built.

Known Phase 5 finding remains: verifier D returned VERIFIED for all 6 BAD F11 paper cases (extra child with another image); do not tune without an amendment. Known Q2 deviations remain recorded in `docs/eval/expected-deviations.json`.
The owner’s Phase 4 interactive checklist remains pending in `docs/phases/PHASE-4-manual-test.md`.
`master` at `b83d305` is not an ancestor of `release-prep`; merge requires a merge commit and is not fast-forwardable. No merge, pull request, or completion tag was created. The owner-managed requested tags are `phase-4-done` and `phase-5-done`; see `docs/RELEASE-PREP.md` for proposed targets and merge commands.

Ignore everything under `reports/`.

## Live Ops

Part B0 implementation is committed and pushed as `7c15fa2`, with fixes `4594046` and `94fc509`. The owner Release solution build passed with 0 warnings and 0 errors. The two new CLI/UI planner tests pass individually (1/1 each). On 2026-11-07, `scripts/live-check.ps1` reported all checks passed, including configured model, Python health, doctor, workspace, DPAPI, scheduler task creation/deletion, and notifier source detection. The script may reuse an already-running server, so its output does not establish that it started a new server; notifier source detection is not a visible-notification test. Full gate and CI for this branch are not verified.

A separate owner-submitted gate excerpt reported `Jarvis.E2E.Tests.EvalTaskCatalogTests.Checked_In_Catalog_Is_Deterministic_And_Valid_Against_Its_Schema` failing on a generated-versus-checked-in catalog mismatch in solution test run 3. A focused Release rerun with a build passed on the current branch (1 passed, 0 failed, 0 skipped); the full gate has not been rerun.

The current planner is **rule-based fast path first**, with the configured Ollama model used as fallback for requests not handled by rules. CLI and UI now display that strategy and configured model. B1's 30-case opt-in live planner suite is implemented; its default run passes the prompt matrix check and skips 30 model tests. B2's opt-in live search-to-report E2E is implemented and default-skips; it uses actual signed authorization, execution, verification, and API reporting with test-local approval/keying and state. B1 and B2 real-model outcomes remain unverified pending owner execution.

At `fc4bc7c`, the search verifier independently enumerates signed-root results without reading receipt output. The focused E2E suite reported **133 passed, 2 failed, 2 skipped**: the F7 and F8 BAD search faults returned VERIFIED instead of their expected FAILED. See `docs/eval/FINDINGS.md`; this remains an unresolved evaluation-contract finding. The focused verification suite reported **96 passed, 0 failed, 2 skipped**. Full gate and CI on this head are not checked.

B3 live mutation tests were added in `fc4bc7c` but have not been run with the model; B3 is not complete. B4–B9 remain incomplete. Four additional roadmap/summary/script files remain untracked and contain unverified or incorrect guidance; do not use the untracked CORE-1 script as a gate.

On 2026-11-08 the owner ran the opt-in live search E2E: **0 passed, 1 failed, 0 skipped** because the planner returned no search step. The submitted output did not include the plan status, message, or entities; its cause is not yet established. Production `/v1/plan` already uses `OllamaClient` after the rules fast path. The default Ollama client now explicitly uses the configured loopback host rather than the SDK's default host; the live test now reports sanitized plan details on failure. The owner's live test predates that wiring change, so the real-model result after the change remains unverified. The search result-integrity finding remains open.

The owner reran the live search after the host fix: **0 passed, 1 failed, 0 skipped**. The model chose `fs.search_files` but supplied `directory_path` and `file_type`, so registry validation returned `clarify` because `pattern` was missing. The planner prompt now includes enabled supported tool argument schemas from the registry; validation is unchanged. Focused Python planner, mapper, and client tests: **64 passed**; Ruff and mypy passed. Another live-model rerun is needed to verify the prompt change.

After the prompt change, the owner reran the live search E2E and reported **1 passed, 0 failed, 0 skipped**, test time 46.7 seconds, build and test 102.1 seconds, exit code 0. This test asserts an LLM-sourced search plan, test-only approval, signed execution, independent verification, and API reporting. It does not establish UI behavior or correct presentation of search results; the F7/F8 result-integrity finding is still open. Full gate and CI on the current branch remain unchecked.

On 2026-11-08 the owner chose independent evidence as the authoritative search result, with F7/F8 retained as open failures. CLI and UI now present paths from VERIFIED independent search evidence; CLI suppresses executor stdout for all tools and labels remaining receipt diagnostics untrusted. Focused CLI tests: **7 passed, 0 failed, 1 live test skipped**; UI tests: **26 passed**; architecture tests: **10 passed**. The updated live test now checks the CLI result path but has not been run with Ollama since this change. The F7/F8 verifier tests are unchanged and remain open; this presentation change does not make the verifier detect incorrect executor output.

Search evidence excludes reparse-point directories from traversal. As of the current search hardening change, it escalates instead of verifying when a matching file is a reparse point. Focused search verifier tests: **9 passed, 0 failed, 0 skipped**, including a link pointing outside the search root. This is a point-in-time check and does not rule out filesystem changes or reparse-point races after observation. Real-model search after this change remains unverified.

The opt-in live mutation test now explicitly requires VERIFIED completion for approved file, folder, and Kannada-file creation. Both live search and mutation tests compiled and were skipped with live mode disabled (**0 passed, 2 skipped**); their real-model rerun is pending. The broader step 3 error, clarification, cancellation, and UI progress work has not been completed.

The owner subsequently ran the two live tests: **1 passed, 1 failed, 0 skipped** (190.4 s). Search passed; the mutation test failed on its first file scenario because no plan response was recorded. The output did not include the orchestrator's failure reason, so the cause is not established. The live tests now run without parallel model contention and report the task state and failure reason if planning returns no response. They compiled with live mode off (2 skipped); another owner-run is needed. No claim is made that serialization fixes the failure.

On the next owner-run of the mutation test, the approved file and folder scenarios and the denied-file scenario passed their assertions, but the fourth scenario could not obtain a folder plan: both host planning attempts timed out after 90 seconds each. Overall: **0 passed, 1 failed, 0 skipped**, test duration 393.7 s. The failure occurred before the simulated approval timeout, so that approval path and the remaining scenarios were not verified. The Ollama client does not currently pass `timeouts.llm_seconds` from settings to the SDK; this is a separate observed configuration gap, not proof of the cause of the slow inference.

The owner's later `ollama ps` showed no model loaded at the time of the diagnostic. This does not establish whether the configured model was using GPU acceleration during the earlier slow request or why that request timed out. Steps 2 and 3 remain incomplete.

The configured Ollama HTTP timeout is now 120 seconds and is passed to the SDK. The production and live-test host plan budget is three times that value plus 30 seconds (390 seconds with this configuration), covering up to three structured-output attempts; a host timeout does not retry the plan. HTTP operation timeouts are not a total inference deadline. Invalid model output now returns clarification, and connection or timeout errors return an explicit error. The orchestrator refuses non-OK plans even if they contain steps and surfaces the planner's message. The UI offers cancellation, warning that started effects may remain; cancellation does not guarantee a synchronous server-side inference has stopped. Focused Python unit and golden tests: 92 passed, then 47 passed in the refined planner selection; Ruff and source mypy passed. Focused Core orchestration tests: 18 passed; E2E API client tests: 10 passed; UI view-model tests: 3 passed. The updated live chain and manual UI cancellation remain unverified; steps 2 and 3 are not complete. F7/F8 remain open. Full gate and CI on this head are not checked.

The owner reran the live search and mutation tests: **1 passed, 1 failed, 0 skipped**, 3m13s. Search passed. Mutation reached the final outside-root case after the six preceding scenarios passed their assertions, but received an approval request instead of a pre-approval rejection; the test stopped before checking whether the outside file existed. The gate was checking path values only as C# strings while deserialized plan arguments were `JsonElement` values. It now preserves JSON types for schema validation and checks paths from the validated JSON arguments. Focused safety gate and path policy tests: **68 passed, 0 failed, 0 skipped**, including outside-root JSON paths for file, folder and search. Executor use-time validation remains independent. The live mutation rerun is still needed; the reported output does not establish whether an outside file was created. Full gate and CI: not checked.

After the path-gate fix, the owner reran the live mutation test: **1 passed, 0 failed, 0 skipped**, test duration 195.8 seconds and build plus test 235.0 seconds; exit code 0. The output recorded model `qwen2.5:7b-instruct` and scenario latency 189150 ms. Its seven scenarios asserted verified file, folder and Kannada file creation, denial, simulated approval timeout, no overwrite of an existing file, and rejection before approval of a newly generated outside-root target. This test uses a test-only approval provider; it does not verify the interactive approval or cancellation UI. The owner did not include the earlier outside-file `Test-Path` result, so the state of that prior target is still unverified. F7/F8 remain open. Full gate and CI: not checked.

The UI now displays startup/planning progress and requests keyboard focus on Deny or Abort in topmost taskbar-visible decision windows. The owner requested launch-only support for additional applications, starting with basic Windows apps and later daily-use apps; no new applications have been added yet. Focused UI tests: **28 passed, 0 failed, 0 skipped**. Interactive dialog visibility, focus, real approval and cancellation remain owner-unverified; see `docs/phases/PHASE-4-manual-test.md`. No claim is made that the UI workflow is end-to-end complete. F7/F8, full gate, and CI remain open or unchecked.

The owner reported a UI request for a daily 3 AM reminder. After approval, the task reported **FAILED** because the independently observed scheduled task did not exist; its Authorization stage reported PASSED. The screenshot text did not establish the registration failure's cause. Current reminders are one-time tasks: their payload and task are deleted after firing, and the registry has no recurrence field, so this system cannot currently fulfill a daily reminder. There is also a separate UI-host wiring defect: reminder authorization derives the action path from the running executable, while the `--jarvis-reminder` dispatcher exists in Jarvis.Cli, not Jarvis.UI. This would prevent a UI-hosted scheduled action from dispatching correctly even if registration succeeded. Neither issue is resolved or live-verified.

For future daily reminders, the owner requested showing a missed reminder when the PC wakes or starts. This behavior is not implemented. Do not equate an accepted one-time reminder with a working daily schedule.

The UI Evidence tab now separately displays nonempty executor error text labeled untrusted; it is not used as verification evidence. This should help diagnose a future reminder attempt, but cannot recover the unrecorded executor error from the owner's previous screenshot. UI view-model tests in Release: **22 passed, 0 failed, 0 skipped**. The initial Debug build could not replace DLLs because the owner's UI was running; it was not stopped. The reminder registration cause, UI dispatcher wiring, one-time live behavior, and daily recurrence remain unresolved. CI: not checked.

The UI now routes `--jarvis-reminder` invocations through the shared composition host and reminder dispatcher, and displays the reminder in a WPF message box instead of opening the main task window. The shared dispatcher remains under Tools, not Verification. UI startup routing tests: **2 passed**; fake reminder dispatcher tests: **8 passed**; architecture tests: **10 passed**. An initial architecture test run caught direct UI-to-Tools dependencies; composition now mediates them, and the unchanged architecture suite passes. None of these tests validates real scheduler registration or desktop delivery. The prior registration failure remains unexplained. A planner guard rejects some common recurring-reminder phrasings with a clarification; it is not a comprehensive recurrence detector or a recurrence implementation. Python focused tests: **55 passed**, Ruff and source mypy passed. Daily scheduling and missed-occurrence handling are not implemented. Full gate and CI not checked.

The owner reported another failed UI reminder for 3 AM today. The screenshot text again showed Authorization PASSED and the independently observed scheduled task absent. At the reported afternoon time, 3 AM today was in the past, but the approved ISO time and executor diagnostic were not supplied, so the cause is not established. The owner also reported a two-minute reminder failed without a notification; its task result details and executor diagnostic were not provided. Real one-time delivery and daily recurrence remain unverified.

On a subsequent UI run the owner reported that a two-minute reminder completed and a notification appeared after two minutes. The submitted screenshot shows the approval dialog with the reminder's future local time and ISO time; it does not show the final verifier result, scheduler XML, cleanup, or notification itself. Delivery is owner-reported, not independently verified in this session. The earlier failed registration's cause remains unknown; daily recurrence and wake/start catch-up remain unimplemented.

The owner selected the daily contract in `docs/architecture/adr/ADR-0007-daily-reminder-contract.md`: one catch-up after missed days, current local wall-clock time, next valid time after a daylight-saving gap, first occurrence during an ambiguous time, and catch-up after sign-in. These are requirements, not implemented behavior. The one-time rule fast path now parses supported local absolute times rather than substituting the current time; invalid, past-today, ambiguous and nonexistent local times return clarification. AI unit tests: **68 passed**, 4 dependency warnings; changed-source Ruff and strict mypy passed. Daily scheduling, persistent recurring payloads, independent recurrence verification, and real wake/start tests are still outstanding. Full gate and CI on this change: not checked.

The owner requested direct event creation in classic Outlook and a separate Jarvis reminder. This is not implemented: the design defers Outlook/Calendar COM, and the current network and component boundaries must remain intact. A read-only local check did not find `outlook.exe` on PATH or an `Outlook.Application` COM registration; this does not prove whether Outlook is installed or configured. The owner supplied a new screenshot of a failed reminder whose independent evidence reports the scheduled task absent; no executor diagnostic or approved timestamp was supplied, so its cause is unknown. No calendar or real scheduled task was accessed during this check.

The owner subsequently confirmed that classic Outlook opens with a configured calendar and requested a proposed design amendment. `docs/architecture/adr/ADR-0008-outlook-calendar-proposal.md` records requirements and blockers; it is not an approved change to the active design. The missing automation registration remains unexplained, and no integration mechanism has been established that satisfies the existing COM and network boundaries. Direct event creation and recurrence remain unimplemented.

On 2026-11-08 the owner showed a calendar request that instead ended with the scheduled-task-not-found verifier result. The screenshot does not establish the planned time or why the task was absent, and it does not demonstrate creation of a calendar event. The existing reminder backend was retested using previously built Debug binaries and fake schedulers: dispatcher **8 passed, 0 failed, 0 skipped**; focused signed-policy, data-location and subsecond-time executor tests **6 passed, 0 failed, 0 skipped**. These do not test Windows scheduler registration, Outlook event creation, or real delivery. No calendar backend exists yet; full gate and CI not checked.

The owner asked to implement a reusable Outlook backend. A further read-only check for `Outlook.Application\CLSID` in current-user and local-machine 32-bit and 64-bit registry views found no registration in any view. This does not disprove the owner's report that Outlook opens and is configured, nor establish the installed edition. The design still defers Outlook integration; a supported integration path that preserves the required authorization, verification, COM-placement and network boundaries has not been established. No Outlook backend code was added and no calendar data was accessed.

The owner requested a cloud collaboration direction and an Outlook sign-in page. `docs/architecture/adr/ADR-0009-cloud-collaboration-direction.md` records that direction and its prerequisites; the active local-only operating boundaries remain in force. No OAuth connection, cloud provider access, or calendar implementation was performed.

On 2026-11-08 the owner selected Google account sign-in as the first future collaboration milestone. The design and ADR now record Google sign-in ahead of the earlier Outlook proposal, without changing the active outbound-network prohibition. Local options/account types and a DPAPI `CurrentUser` credential store were added; focused E2E tests reported **3 passed, 0 failed, 0 skipped**. Browser OAuth, a connect service, Jarvis DI/UI integration, provider API access, and account connection are not implemented. No client JSON or OAuth secret was supplied or accessed. The setup placeholders and blockers are listed in `docs/architecture/adr/ADR-0009-cloud-collaboration-direction.md`.

The `Jarvis.Infrastructure` project has floating `Google.Apis.Auth`, Gmail and Calendar package references. They have not been restored or validated; pin compatible exact versions before a reproducible OAuth build. G1 currently uses a local interface for encrypted token storage and does not depend on those packages.

The untracked `GoogleAuthTest` harness project now targets `net10.0-windows` with executable output, implicit usings and nullable enabled. Its Release build succeeded with 0 warnings and 0 errors. No OAuth flow was run.

On 2026-11-08 ADR-0010 amended the network boundary for an opt-in, exact Google HTTPS host/path policy from the C# host; the optional `integrations.google.network_policy` setting defaults to disabled and is explicitly enabled in the checked-in development configuration. The Python socket guard remains loopback/Ollama-only. OAuth token exchange/refresh, revocation and ID-token certificate retrieval use the controlled Google HTTP factory; generated API services must be created through that factory. API methods are read-only (`GET`/`HEAD`); OAuth token and revocation requests use `POST`. The WPF app now composes Google account status/connect/disconnect and service switches; local DPAPI deletion and provider revocation are reported separately. Focused mocked network-policy, OAuth-refresh/revocation and API tests: **56 passed, 0 failed**; Google account UI tests: **35 passed, 0 failed**; Python network-guard tests: **6 passed, 0 failed**. WPF Release build: **0 warnings, 0 errors**. No live Google request was made. Browser authorization page loads and redirects remain outside the .NET handler boundary. Calendar/Gmail/Drive/Meet API execution is not implemented. Full check-all and CI: not checked.

On 2026-11-10 [ADR-0012](architecture/adr/ADR-0012-prompt-bar-gmail-summary.md) was amended so Gmail search shows only subject/sender/date metadata for non-spam messages without fetching bodies or summarizing them. "Today's mail" uses a local-day date range and lists up to 100 matches. The UI fetches and summarizes only the selected message after an explicit Explain request; Ollama stays loopback-only with redirects/proxies disabled and a 180-second timeout. WPF Release build passed with **0 warnings and 0 errors**; the existing UI suite passed (**36 passed, 0 failed, 0 skipped**). No live Gmail/Ollama request was made.

On 2026-11-09 [ADR-0011](architecture/adr/ADR-0011-google-calendar-gmail-read-only-ui.md) added the first Google API slice: explicit user-triggered display of up to 10 upcoming primary-calendar events and up to 10 recent Gmail inbox messages (headers and snippet only). Both services use the controlled Google transport and read-only scopes; message bodies and attachments are not fetched. Drive and Meet are disabled in `config/settings.json` and remain unimplemented. Focused mocked Google transport/reader/OAuth tests: **59 passed, 0 failed**; WPF UI tests: **36 passed, 0 failed**; WPF Release build passed as part of the test run. No live Google account data was accessed; full gate and CI were not run.

On 2026-11-10 the user approved broad HTTP/HTTPS browsing only in a dedicated user-operated WebView2 profile, while Python and C# API-client restrictions remain unchanged; [ADR-0013](architecture/adr/ADR-0013-webview-browser-network-boundary.md) records the exception. The WPF workspace phase is implemented: manual navigation, tabs, a dedicated WebView2 profile, popups redirected to new tabs, and URL scheme/credential checks. Downloads and site permissions are denied. Focused UI tests passed (**45 passed, 0 failed, 0 skipped**); the Release UI build passed with **0 warnings and 0 errors**. `git diff --check` passed. No live website was opened, so browser runtime behavior is not verified. Browser automation, DOM observation, Browser Chat, dynamic tools, persistence and agent safety are not implemented. Full `scripts/check-all.ps1` and CI were not run. See [PHASE-6.md](phases/PHASE-6.md) for scope and reproduction commands.

On 2026-11-10 [ADR-0014](architecture/adr/ADR-0014-prompt-bar-browser-navigation.md) added explicit main-prompt browser opening: only “in browser open …” / “open … in browser” requests go to a dedicated authenticated loopback resolver. Ollama returns a validated HTTP/HTTPS destination or a clarification; WPF applies its URL policy before opening a new tab. Page content, native-app execution, and browser automation remain out of scope. AI-server unit tests: **74 passed** (including 3 mocked browser-resolution tests); Ruff and mypy passed. WPF UI tests: **53 passed, 0 failed, 0 skipped**; authenticated browser API-client test: **1 passed**. No live Ollama request or WebView2 navigation was performed. Full `scripts/check-all.ps1` and CI were not run. See [PHASE-7.md](phases/PHASE-7.md).

On 2026-11-10 [ADR-0014](architecture/adr/ADR-0014-prompt-bar-browser-navigation.md) was extended after the user confirmed no Google Search API credentials are available. Prompts that explicitly request an internet/browser search now go to the authenticated loopback AI server for a concise query; if Ollama fails, the original query is used. WPF opens an encoded Google results URL in WebView2 for the user to choose. Jarvis does not retrieve/rank result links or send page content to Ollama; automatic selection needs a separately configured search API. AI-server unit tests: **76 passed**; Ruff and mypy passed. WPF UI tests: **65 passed, 0 failed, 0 skipped**; authenticated search API-client test: **1 passed**. No live Ollama or browser navigation was performed. Full `scripts/check-all.ps1` and CI were not run. See [PHASE-8.md](phases/PHASE-8.md).

The browser-runtime abstraction phase is implemented: `Jarvis.Browser.Core` now defines engine-neutral runtime, tab, and state contracts, and the WPF workspace uses a WebView2 adapter for tab lifecycle, navigation, history, and observable state. Existing URL validation, popup handling, and download/permission denial remain in place. Focused browser state tests: **3 passed**; complete WPF UI suite: **68 passed, 0 failed, 0 skipped**; Release UI build: **0 warnings, 0 errors**. No live WebView2 navigation was performed. `scripts/check-all.ps1` was not run because it executes real scheduler tests reserved for the owner's desktop session. DOM observation, browser tools, model-driven actions, Browser Chat, persistence, and agent safety remain unimplemented. See [PHASE-9.md](phases/PHASE-9.md).

The user approved local browser-page observation with explicit confirmation before each disclosure of page content to local Ollama; [ADR-0015](architecture/adr/ADR-0015-browser-observation-privacy.md) records the boundary. An **experimental, unwired observation foundation** and snapshot models were added. Specification Phase 4 is **incomplete**: live element resolution, reliable stale-reference rejection and real WebView2 observation tests remain outstanding, and page-script results cannot be trusted as authorization or verification evidence. No observation is connected to the UI or model, and no page content was disclosed. WPF UI suite: **73 passed, 0 failed, 0 skipped**; Release UI build: **0 warnings, 0 errors**. Full `scripts/check-all.ps1` and CI: not run. Browser Chat, tools and model-driven actions remain unavailable. See [PHASE-10.md](phases/PHASE-10.md).

On 2026-11-11 the experimental DOM snapshot was connected to an explicit **Inspect page** button in the browser workspace; the panel presents locally captured text, frames, element details and partial-capture warnings. It clears on navigation, browser-tab changes and workspace unload. No content is sent to Ollama. WPF UI tests: **75 passed, 0 failed, 0 skipped**; focused snapshot tests after the final formatter change: **7 passed, 0 failed, 0 skipped**; Release UI build: **0 warnings, 0 errors**. Real WebView2 inspection and frame coverage were not tested. Spec Phase 4 remains incomplete because live element resolution and safe stale-reference rejection are not implemented. Full `scripts/check-all.ps1`: not run (includes owner-operated real scheduler tests); CI: not checked. See [PHASE-10.md](phases/PHASE-10.md) for manual testing and limitations.

On 2026-11-11 the owner reported an `amazon.in` browser request still processing after three minutes. The browser resolver previously sent even explicit addresses to Ollama; with the configured 120-second per-model timeout, up to three schema-validation attempts and a host timeout of 390 seconds were possible. The exact cause of that reported run was not captured. Explicit browser URLs and hostnames now bypass the model after URL-policy validation; invalid explicit addresses are rejected. Named sites still use Ollama and can remain slow. Search no longer overwrites tab-creation errors with a success message. WPF UI tests: **80 passed, 0 failed, 0 skipped**; isolated-output Release build: **0 warnings, 0 errors**. The normal Release build failed because an existing Jarvis.UI process held its executable open; that process was not stopped. An isolated WebView2 startup diagnostic did not finish in its 30-second observation window, so real browser navigation and its cause remain unverified. Full `scripts/check-all.ps1`: not run; CI: not checked. Restart Jarvis after rebuilding to load the change.

Browser startup follow-up: a controlled diagnostic reproduced an initialization-order defect: a WebView2 control initialized before being attached to a WPF window did not finish within eight seconds, but initialized after attachment. The workspace now attaches the view before initialization, serializes tab creation, and reports a 30-second creation timeout; its initial blank tab no longer supersedes a concurrently requested tab. An isolated production-runtime diagnostic loaded and inspected a loopback page, and an actual workspace diagnostic loaded the page and displayed its local DOM snapshot. WPF UI tests: **80 passed, 0 failed, 0 skipped**; Debug and isolated-output Release builds: **0 warnings, 0 errors**. A point-in-time machine sample showed approximately 778,556 KB free physical memory and 91% CPU load; it does not establish the cause of the owner's original report. No live Amazon navigation was tested, and the original session was not traced. Full `scripts/check-all.ps1`: not run (includes owner-operated scheduler tests); CI: not checked. See [PHASE-10.md](phases/PHASE-10.md).

On 2026-11-11 the owner reported that browser opening now works and requested a browser chat that uses page inspection and local Ollama to operate the site, with execution in C#. For the first scope the owner selected website search, explicit confirmation before each page-content disclosure, approval before every action, and independent verification before completion. A bounded search-field metadata projection now emits only snapshot-local numeric indices, without copying page strings or URLs; it is not wired to the model or any action. The existing snapshot contains arbitrary page text and attributes, and its element references are not live targets; neither is ready for model disclosure or execution. Registered browser tools, disclosure UI, signed browser authorization, independent browser verification, and chat remain unimplemented. The existing Inspect page UI remains unchanged. Focused metadata tests: **4 passed**; WPF UI suite: **84 passed, 0 failed, 0 skipped**; isolated Release build: **0 warnings, 0 errors**. Normal Debug output was locked by the running Jarvis UI; it was not stopped. Full gate not run (owner-operated scheduler tests); CI: not checked. See [PHASE-10.md](phases/PHASE-10.md).

On 2026-11-11 an internal observation-only WebView2 CDP path was added for potential main-frame search inputs. It outputs candidate indices without page strings and re-enumerates CDP nodes to reject removed, replaced or changed candidates; navigation and disposal invalidate observations. A local WebView2 loopback diagnostic found a search input and rejected it after replacement. WPF UI suite: **92 passed, 0 failed, 0 skipped**; isolated Release build: **0 warnings, 0 errors**. This is not authorization or independent verification and is not connected to the UI or model. Search-field classification is heuristic, shadow roots/child frames and visibility are not covered, and the check-to-action race is unresolved. Browser chat, disclosure approval, signed browser execution and independent verification are still absent; the requested website automation is not ready to test. No live website was tested. Full gate: not run (owner-operated scheduler tests); CI: not checked. See [PHASE-10.md](phases/PHASE-10.md).

On 2026-11-11 CDP search observation invalidation was hardened after mocked tests reproduced invalidated observations being returned by in-flight capture/revalidation and remaining usable after revalidation failure. A revision prevents stale in-flight returns; failed or cancelled revalidation invalidates the observation. Tab selection changes and workspace unload now invalidate affected observations; inputs explicitly marked hidden or aria-hidden are excluded. These changes do not establish CSS visibility or eliminate the later check-to-action race. WPF UI suite: **96 passed, 0 failed, 0 skipped**; isolated Release build: **0 warnings, 0 errors**. Tab-switch behavior has not been tested with a live workspace, and browser chat, signed execution and independent verification remain absent. Full gate: not run (owner-operated scheduler tests); CI: not checked. See [PHASE-10.md](phases/PHASE-10.md).

On 2026-11-11 the CDP search observer gained local layout filtering for computed visibility, opacity, positive-size bounds and transparent/unmeasurable element ancestors. A bounded-for-parsing raw DOM snapshot can contain private page data and is neither logged nor sent to the model. A local WebView2 diagnostic found a visible search field, excluded a CSS-hidden field and transparent ancestor, and rejected the field when it became hidden. UI suite: **105 passed, 0 failed, 0 skipped**; isolated Release build: **0 warnings, 0 errors**. Occlusion, viewport/clipping, shadow roots and child frames, and the check-to-action race remain unresolved; the filter is not authorization or verification. Browser chat, disclosure approval, signed execution and independent verification are still absent. Full gate: not run (owner-operated scheduler tests); CI: not checked. See [PHASE-10.md](phases/PHASE-10.md).

On 2026-11-11 the page-disclosure and link-opening path was implemented after the safety-policy update in [ADR-0017](architecture/adr/ADR-0017-safe-page-disclosure-and-link-actions.md). The browser chat previews a filtered, URL-free snapshot and requires explicit disclosure consent before sending page text and temporary link IDs to the local planner. Only a typed `open_link` proposal can proceed; the registered operation requires separate approval and single-use signed authorization. The current page and link target are revalidated before CDP navigation, and a Jarvis.Verification component checks browser-engine address evidence independently. Forms, purchases, bookings and other actions are out of scope. WPF UI tests: **111 passed**; Release UI build: **0 warnings, 0 errors**; Architecture: **10 passed**; SafetyGate: **22 passed**; BrowserOpenLinkVerifier: **4 passed**; ApiClient: **13 passed**; Python planner tests: **13 passed**, Ruff and mypy passed; `git diff --check` passed. Full `scripts/check-all.ps1` was not run (owner-operated real-scheduler tests and five-minute command limit); CI: not checked. No live WebView2 open-link approval/action/verification test was performed. Filtering remains heuristic, so exact-preview consent is mandatory. Details and commands: [PHASE-10.md](phases/PHASE-10.md).

On 2026-11-11 a user-reported disclosure block exposed that bounded/truncated snapshots and unavailable child frames were treated as inactive observations. The disclosure path now accepts active, loaded partial observations and warns in the exact consent preview when text/elements are truncated or frames are omitted. Inactive/loading pages and credential-like content remain blocked. Freshness checks still bind to the same active tab and main-document token/version; proposed links must independently revalidate as the same visible, enabled target before execution. UI tests: **115 passed**; isolated Release UI build: **0 warnings, 0 errors**. The running UI held its normal output DLLs, so verification used isolated output paths; the updated app has not yet been launched or manually exercised against Amazon. Full gate and CI: not checked. See [PHASE-10.md](phases/PHASE-10.md).

On 2026-11-11 the owner reported browser actions failing after disclosure. Their transcript showed HTTP 422 because the page projection included empty link labels, rejected by the AI server schema before planning. The host now omits blank-labelled links from the disclosure and actionable candidates, reapplies the 500-character title and label bounds after redaction, and checks both the sanitized label and a local raw-label fingerprint for freshness. No authorization or privacy checks were removed. Regression tests reproduced the projection defects and a redaction-masked label change. UI tests: **118 passed, 0 failed, 0 skipped**; isolated Release UI build: **0 warnings, 0 errors**; browser planner Python tests: **13 passed**. The reported Amazon flow and live actions were not retested; full gate and CI: not checked. See [PHASE-10.md](phases/PHASE-10.md).

On 2026-11-11 the owner provided a subsequent transcript: one requested link was proposed correctly, two proposals were unrelated to the requests, and all three approved actions failed the generic freshness check. The exact failed freshness condition was not logged. The current observer changes its DOM version for any page mutation, so unrelated updates are a plausible but unconfirmed cause. The owner approved investigating targeted revalidation, but it is **not implemented**: current snapshot element IDs are positional, not stable node identities, and retaining the existing whole-document check is necessary until a safe identity binding is built and tested. Added distinct, URL-free freshness failure categories and UI messages; no safety check was relaxed. UI tests: **120 passed, 0 failed, 0 skipped**; isolated Release build: **0 warnings, 0 errors**. No live Amazon rerun was performed; planner relevance remains an open issue. Full gate and CI: not checked. See [PHASE-10.md](phases/PHASE-10.md).

On 2026-11-11 a later owner transcript showed that the correct Mobiles link was approved but failed the page/document freshness category; the exact subcondition is still unknown. The owner requested stable-node link revalidation, form filling, button clicks, and separately approved non-transactional submissions, excluding sensitive fields and transactional/destructive actions; the proposed scope is recorded in ADR-0017 but **is not implemented or enabled**. The browser planner was also discarding its validated clarification message and always showing a generic capability notice. It now includes the bounded clarification alongside that notice without enabling further actions. Browser planner tests: **15 passed**; Ruff, mypy and Pylance syntax checks passed. Live model, browser action, full gate, and CI: not checked. See [PHASE-10.md](phases/PHASE-10.md).

On 2026-11-11 the owner requested opening approved browser-agent links in a new tab by default. This is recorded as proposed work in ADR-0017, **not implemented**. Current code opens in the source tab after source-page freshness validation; changing tabs alone would not avoid that check. The current tab-creation path also selects the new tab, which cancels the active chat action; new-tab execution therefore requires coordinated cancellation, explicit signed authorization, and destination-tab verification in addition to the unfinished stable-node validation. No tests or CI were run for this documentation-only follow-up.

On 2026-11-11 the owner requested completing stable-node revalidation and default new-tab opening. ADR-0017 records the approved direction. A host-only `CdpLinkNodeBinding` primitive and four tests were added for consistent capture, reordered nodes, replacement, navigation, missing and duplicate identities. **This is groundwork only, not wired to CDP or the action flow:** tests use supplied node IDs; the existing page-wide rejection and same-tab navigation remain. UI tests: **124 passed, 0 failed, 0 skipped**; isolated Release build: **0 warnings, 0 errors**. Real snapshot-to-node binding, signed new-tab execution, destination verification, cancellation/race tests, and live WebView2 testing are still required. Full gate and CI: not checked. See [PHASE-10.md](phases/PHASE-10.md).

On 2026-11-11 the stable-node and default new-tab flow was connected: a local CDP backend-node binding is captured before planning, the selected node is revalidated after separate approval, and `browser.open_link` signs `mode: new_tab`. The verifier now requires a pre-action tab-identity baseline and destination-tab evidence; the workspace provides these from the browser runtime. The user can still decline disclosure or action approval, and changing tabs or cancellation aborts. General form filling, button clicks, sign-in and transactions remain unimplemented. UI tests: **132 passed, 0 failed, 0 skipped**. The agent reported Safety **129 passed** and Verification **133 passed, 2 skipped**. An isolated Release build passed with **0 warnings and 0 errors**. A live loopback WebView2 smoke test passed for CDP binding, unrelated mutation, node replacement, cancellation and distinct destination-tab evidence; it did not test the approval/Ollama flow end-to-end. Real-site behavior remains unverified. Full gate: not run (owner-operated scheduler); CI: not checked. See [PHASE-10.md](phases/PHASE-10.md).

On 2026-11-11 the user reported YouTube search failing with `The page layout snapshot contains duplicate layout nodes` and Amazon link binding failing with `The page changed while link identities were captured`. The layout parser previously rejected every repeated CDP layout node; it now combines fragments conservatively and retains malformed-layout checks. The link observer now retries transient capture changes up to three times, without relaxing any per-attempt consistency check or crossing navigation. The transcript alone does not establish which consistency condition failed on Amazon, and a continuously changing page can still fail closed. UI suite: **137 passed, 0 failed, 0 skipped**; focused layout/link/search regression run before the last navigation test: **33 passed**; isolated Release build **0 warnings, 0 errors**. A reusable loopback page and destination were served successfully over HTTP, but their full Ollama, approval, action, and verification path was not exercised; neither YouTube nor Amazon was retested. Full gate not run (owner-operated scheduler); CI: not checked. Changes remain uncommitted in a pre-existing shared dirty worktree. See [PHASE-10.md](phases/PHASE-10.md).

On 2026-11-11 a subsequent transcript showed one Mobiles request cancelled, an External HDD request clarified despite the label being visible, and a different approved `main content` link successfully opening and verifying in a new tab. The exact reason for the model's clarification is unknown. The local planner now resolves the narrow `open <label> link` form against exact case-insensitive, whitespace-normalized approved labels before invoking Ollama. A unique match returns its temporary ID; missing or duplicate labels clarify. This is a proposal only; disclosure, separate action approval, signed authorization, revalidation and verification remain. Browser planner tests: **20 passed**, two dependency deprecation warnings; Ruff, mypy and Pylance syntax checks passed. A synthetic direct planner call returned the expected ID; an earlier synthetic Ollama call exceeded 30 seconds. No real-site or end-to-end retest, full gate or CI check was performed. The active AI-server process must be restarted to load this Python change. The work remains uncommitted in the pre-existing dirty worktree. See [PHASE-10.md](phases/PHASE-10.md).

On 2026-11-11 the owner requested publishing the browser work on `live-ops` and explicitly approved pushing its 30 earlier local commits as well. The browser implementation, related tests and policy documentation are prepared for commit; unrelated existing worktree changes are excluded. Prior gate and real-site limitations above remain unchanged; CI for this push is not checked.

On 2026-11-16, the remaining local worktree changes were committed and pushed to `origin/live-ops`: the Windows setup script adjustment, the reminder executor edit, the Google authentication test harness, the CORE-1 verification script, and the development/session handoff documents. A machine-specific path in the handoff document was generalized before publishing. `git diff --cached --check` reported trailing spaces in the new Markdown documents; no tests or CI were run for this synchronization.

On 2026-11-23, UI redesign work started on branch `ui-redesign`. The WPF project is now targetting .NET 10 and uses a central dark-violet glass theme with shared control styles, a custom draggable title bar, Windows Mica/dark-mode/rounded-corner P/Invoke fallbacks, and themed browser and decision surfaces. Added `WPF-UI` 4.3.0. The complete solution build passed with 0 warnings and 0 errors; UI tests passed 137/137 and architecture tests passed 10/10. Manual title-bar, DPI, Mica, browser, and approval-dialog interaction remains owner-verified. No business logic or event handler behavior was changed.

On 2026-11-23, a black/empty redesigned window was reported. An attempted native-window fallback exposed a WPF startup exception: the glass-card `CornerRadius` resource was a `Double`, not a `CornerRadius`. The resource now has the correct type. The window now uses native WPF `WindowChrome` rather than `FluentWindow`; the unused WPF-UI package and Mica request were removed. The tab template now displays headers rather than page contents. A live Debug launch displayed the prompt, controls and all nine tab labels after the fixes; the visual check preceded the equivalent change from a literal radius to a correctly typed resource. Release solution build: 0 warnings, 0 errors; UI tests: 139 passed, 0 failed, 0 skipped, including two new theme regression tests. Title-bar interactions, DPI, complete workflows and a live launch of the final resource revision remain unverified. Full gate not run; CI: not checked.

On 2026-11-28, browser link review found that destinations were silently truncated at 2,000 characters before authorization and navigation. The capture now preserves targets through 8,192 characters and omits longer ones with a partial-snapshot warning; approvals, signing, revalidation and verification are unchanged. Synthetic browser-script regression: 5 passed; focused UI browser/CDP tests: 101 passed; browser link verifier: 28 passed; SafetyGate: 25 passed. The Node regression runs separately from .NET tests. No real-site or end-to-end approval/Ollama/WebView2 test was performed; full gate and CI not checked. See [PHASE-10.md](phases/PHASE-10.md).

The owner later reported a permission-related browser-chat error for "open the best cpp tutorial" on YouTube. The exact error and a live reproduction were not provided; its cause is unknown, and the link-length fix has not been shown to resolve it.

On 2026-11-29, Browser Knowledge Space Phase 1 added a bounded domain record
for a named, user-curated collection. It accepts only unique temporary IDs from
the current visible-link disclosure, with a default 25-page/one-hop budget;
there is no crawl, page-content storage, Ollama disclosure, indexing or Q&A.
Existing browser safety rules are unchanged. Browser Core Release build passed
with 0 warnings and 0 errors. The new focused UI-hosted domain tests were not
verified because the UI dependency-chain build did not complete within the
30-second command observation cap. Full gate and CI: not checked. See
`docs/phases/PHASE-11.md` and ADR-0018.

On 2026-11-29, the owner selected human approval for system-changing operations
and approved a verified-next-step state-machine transition. WPF and CLI now
explain known operations and their verification; the safety gate enforces at
least medium risk for all registered tools except `fs.search_files`, and
correctly propagates final advisory/policy risk to approval and authorization.
Validated multi-step plans continue only after VERIFIED and separately approve
each step. Release tests: Core 75, Safety 132, UI 152, Architecture 10, focused
E2E console approval 5; all passed without skips. This is not a live workflow
test. Winget installs/removals, PATH updates, health checks and in-place plan
editing remain unimplemented; package-service access is not authorized by the
current network policy. Full gate and CI not checked. See
[PHASE-automation.md](phases/PHASE-automation.md) and
[ADR-0019](architecture/adr/ADR-0019-automation-approval-and-step-lifecycle.md).

On 2026-11-29, the owner reported "Application 'flutter' is not in the
allowlist" for "set up the flutter for my laptop". A focused local Python
check confirmed the rule fast path returns no intent for that request and
`ToolMapper` rejects `app.launch` with `app_id=flutter` with the exact reported
message. This reproduces the mapping failure, not the live model call. No
allowlist or safety check was removed: an application launch is not an SDK
installation, and package installation remains unimplemented. No tests or CI
were run for this diagnosis.

On 2026-12-02, the owner reported that a YouTube tutorial request failed with
page-change and potential-credential messages. The link observer rejects an
unstable capture after retries; the disclosure filter blocks credential-related
words or token-like text before sending page content to Ollama. The particular
trigger and the cause of the reported page change were not captured, so neither
is confirmed; no live reproduction was performed. No browser code was changed.
The owner requested unrestricted page context for Ollama and declined a
filtered, previewed alternative. Unrestricted disclosure conflicts with the
existing credential and per-disclosure protections, so no change was made; a
compatible approach remains unresolved.

Later the owner requested links-only access. Browser chat now offers only
eligible visible link labels and temporary IDs, omitting page title and text;
credential-like labels and destinations with recognized credential parameters
are excluded.
Each disclosure still requires confirmation, and link approval, binding,
revalidation and verification are unchanged. Focused UI disclosure, observer
and knowledge-space tests: **35 passed, 0 failed, 0 skipped**; browser link
verifier tests: **28 passed, 0 failed, 0 skipped**. No live YouTube or
end-to-end test was performed; changing pages can still fail binding, and
credential filtering is heuristic. Cart actions are not implemented. Full
gate and CI: not checked.

The owner requested a generalized find-product and add-to-cart workflow and
accepted stopping on unsafe or ambiguous controls and reporting an unverified
result when cart changes cannot be independently confirmed. Current browser
actions do not include cart mutations, and arbitrary page labels cannot prove
that a click is non-transactional or that a specific product entered the cart.
No cart action was implemented; site-specific evidence or another trustworthy
site contract is needed before a site can be supported.

Flutter SDK installation work is in progress, not usable end to end: the typed
planner and registry entries exist, and executor drafts have been added, but
the executors are not wired and independent Flutter verification is not built.
The targeted planner tests passed (15 tests); the installer, PATH changes,
approval flow, full gate, and CI have not been verified. No Flutter installation
was performed.

On 2026-12-04, the owner requested publishing the current local code to
`master`. The Release solution build passed with 0 warnings and 0 errors.
Focused Release tests passed: Architecture 10, Core 75, Safety 132, and UI
154, with 0 failures and 0 skips. The selected Python planner and rule tests
passed 15 tests, and the browser observation script reported 5 regressions
passed. The full gate, real scheduler and end-to-end workflows were not run;
CI: not checked. `origin/live-ops` has a separate search verification commit
`b88ec34` that is not included in the current `ui-redesign` code or this
merge. The existing incomplete-feature and verification limitations remain.
