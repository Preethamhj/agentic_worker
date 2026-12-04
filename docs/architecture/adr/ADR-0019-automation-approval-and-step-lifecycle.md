# ADR-0019: Automation approval and step lifecycle

Status: Accepted (2026-11-29, owner approved the state-machine change)

The owner selected human approval for system-changing operations, rather than
for every read-only query. Every registered tool except the known read-only
`fs.search_files` has at least medium risk. Higher policy or advisory risk is
preserved; unrecognized risk is high. A handler must approve the validated
canonical arguments before authorization and execution. Approval dialogs and
the CLI show deterministic operation descriptions and verification summaries,
not model-authored claims. Unknown operations are identified as unknown.

The existing state machine treated the first verified step as a terminal
completed task. For multiple steps, the host now validates step identities,
ordering and dependencies before execution. After one step is VERIFIED, it
may validate and request approval for the next one; completion occurs only
after the final step is VERIFIED. Denial, failure, cancellation, timeout or
an unresolved escalation stops the workflow. Terminal states remain terminal.

The description says only that the step was proposed for the request; it
does not claim to know the planner's reasoning or all possible side effects of
a launched application. To change the plan, the user must deny the current
step and submit a new request. An in-place edit/replan facility is not built.

No winget or package-management tool is authorized by this decision. The
existing external-network restrictions are unchanged. Package installs,
uninstalls, PATH changes and registered setup health checks are not implemented.
