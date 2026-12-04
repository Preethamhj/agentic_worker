# Automation phase: approval and verified steps (incomplete)

## Summary

The owner selected approval for system-changing operations and approved the
verified-step state-machine transition. WPF and CLI approval prompts now
describe known operations, their effects and independent verification, while
retaining canonical arguments and deny-by-default behavior. The safety gate
enforces at least medium risk for every registered tool except `fs.search_files`,
preserves higher advisory risk, and presents the final risk correctly. Invalid
risk values are high. Multi-step plans are checked for unique identities,
increasing order and satisfied earlier dependencies. Each step is separately
approved and independently verified before the next, and only the final
verified step completes the task. The UI presents the latest verification
attempt per step.

## Files changed

- `windows-host/src/Jarvis.Contracts/ApprovalExplanation.cs`, `RiskLevel.cs`
- `windows-host/src/Jarvis.Core/StateMachine.cs`, `TaskOrchestrator.cs`
- `windows-host/src/Jarvis.Safety/SafetyGate.cs`
- `windows-host/src/Jarvis.Cli/ConsoleApprovalHandler.cs`
- `windows-host/src/Jarvis.UI/Handlers/WpfDecisionDialogPresenter.cs`
- `windows-host/src/Jarvis.UI/ViewModels/ApprovalViewModel.cs`, `TaskViewModel.cs`
- `windows-host/tests/Jarvis.Core.Tests/StateMachineTests.cs`, `OrchestratorAndQueueTests.cs`
- `windows-host/tests/Jarvis.Safety.Tests/SafetyGateTests.cs`
- `windows-host/tests/Jarvis.UI.Tests/ViewModelTests.cs`
- `docs/DESIGN.md`, `docs/architecture/adr/ADR-0019-automation-approval-and-step-lifecycle.md`,
  `docs/STATUS.md`, and this report

## Tests and gates

Release: Core **75 passed**, Safety **132 passed**, UI **152 passed**,
Architecture **10 passed**, focused E2E console approval **5 passed**;
none failed or skipped. The new state-machine and risk regressions were run
and failed before implementation. Formatting verification passed for the
changed C# files. No interactive UI, real multi-step run, full gate, real
scheduler, or CI was checked. The full gate includes owner-operated scheduler
tests and may exceed the five-minute execution limit.

## Decisions, deviations and limitations

The state transition is the owner-approved amendment to DESIGN section 8.
Read-only queries may still prompt depending on the host. Descriptions provide
no invented planner reasoning and cannot enumerate effects of arbitrary
launched apps. Deny and submit a new request to change a plan; editing or
replanning only remaining steps is not implemented. Winget package installation
and removal, PATH changes and registered setup health checks are not built;
the existing network policy does not authorize the package-service access.
No live package installation, arbitrary commands, elevated execution, network
policy exception or verification bypass was added.

## Reproduce from repository root

```powershell
dotnet test windows-host\tests\Jarvis.Core.Tests\Jarvis.Core.Tests.csproj -c Release --no-restore --disable-build-servers -m:1
dotnet test windows-host\tests\Jarvis.Safety.Tests\Jarvis.Safety.Tests.csproj -c Release --no-restore --disable-build-servers -m:1
dotnet test windows-host\tests\Jarvis.UI.Tests\Jarvis.UI.Tests.csproj -c Release --no-restore --disable-build-servers -m:1
dotnet test windows-host\tests\Jarvis.Architecture.Tests\Jarvis.Architecture.Tests.csproj -c Release --no-restore --disable-build-servers -m:1
dotnet test windows-host\tests\Jarvis.E2E.Tests\Jarvis.E2E.Tests.csproj -c Release --no-restore --disable-build-servers -m:1 --filter 'FullyQualifiedName~ConsoleApprovalHandlerTests'
.\scripts\check-all.ps1
```
