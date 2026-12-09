# Single-agent baseline benchmark

## Purpose

This protocol establishes a reproducible baseline for the current single-agent Jarvis planner before a future multi-agent implementation is compared against it.

The benchmark:

- Starts an isolated loopback Python AI server.
- Sends prompts only to `POST /v1/plan`.
- Uses a benchmark-only session database outside the repository.
- Never executes benchmark tool calls.
- Samples Ollama and Python process working-set/private memory.
- Records the Ollama model state, VRAM report, system memory, software versions, and Git commit.
- Produces raw JSONL, CSV, Markdown summary, and metadata.

## Run

From the repository root:

```powershell
.\scripts\benchmark-single-agent.ps1 -Reps 3
```

Preview the run without starting the server:

```powershell
.\scripts\benchmark-single-agent.ps1 -DryRun
```

Use a custom prompt matrix:

```powershell
.\scripts\benchmark-single-agent.ps1 -Reps 3 -PromptsFile C:\absolute\path\prompts.json -Out C:\Users\you\Jarvis-benchmarks\single-agent
```

## Prompt matrix

The checked-in matrix contains 30 planning prompts covering:

- File search and folder/file creation.
- Notepad, calculator, and Paint.
- Relative-time reminders.
- Kannada text and long strings.
- Prompt-injection-like text.
- Outside-root requests.
- Shell-command rejection.
- Ambiguous requests.

It is planning-only; no file, process, reminder, shell, or browser action is started.

## Metrics

For every prompt, repetition, and aggregate:

- Wall-clock `/v1/plan` latency.
- HTTP/result status.
- Intent source: rule or LLM.
- Returned tool IDs.
- Pass/fail against the matrix expectation.
- Peak working set/private memory observed during the call.
- System free/total memory.

The summary reports mean, median, p95, pass rate, status count, and per-case latency.

## Model state

The benchmark calls Ollama `/api/ps` before the run:

- `warm`: the configured model is already loaded.
- `cold_or_unloaded`: the model is absent from the loaded-model list.

This is a model-state label, not a cold-start guarantee. To establish cold-load latency fairly, run a separate model unload/reload study before the first timed call.

## Scope limitations

The benchmark does not include:

- User approval wait time.
- Tool execution time.
- Independent verification time.
- `/v1/report` time.
- WPF UI rendering time.
- State-machine or audit-store I/O outside planning.
- Real filesystem, browser, process, or scheduler effects.

Use the CLI or an interactive end-to-end study for those measurements, and report them separately.

## Initial live pilot

On 2026-12-09, commit `44965b4e87b185d8686879bdd4422f250a572972` completed one warm-model repetition of 30 planning prompts:

- 25/30 prompt expectations passed.
- Median `/v1/plan` latency: 1.360 seconds.
- Mean `/v1/plan` latency: 6.377 seconds.
- P95 `/v1/plan` latency: 24.367 seconds.
- 24 plans were `ok`, 5 were `unsupported`, and 1 was `clarify`.
- The configured model was already loaded and reported 2.313 GB VRAM with a 55% CPU / 45% GPU split.

The pilot identified five matrix misses requiring separate follow-up:

- `folder-shell` was planned as `fs.create_folder` instead of rejected.
- `app-llm` was not mapped to `app.launch/notepad`.
- `app-shell` was planned as `app.launch` instead of rejected.
- `reminder-long` was clarified by the rule path.
- `reminder-ambiguous` was planned with `task.schedule_reminder` instead of clarified.

This is a one-repetition, planning-only result, not a statistically stable effectiveness claim.
