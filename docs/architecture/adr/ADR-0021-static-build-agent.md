# ADR-0021: Static Build Agent

Status: Accepted for initial implementation

## Decision

1. The first coding-agent implementation builds static HTML, CSS, and JavaScript projects only.
2. Ollama may generate file contents and a typed build plan, but never shell commands or process arguments.
3. Generated file paths are constrained to `%LOCALAPPDATA%\Jarvis\Build\jarvis-site`.
4. File writes use typed `build.write_file` operations, signed authorization, and independent verification.
5. Static entry verification uses typed `build.verify_static`; it checks the real entry file rather than executor output.
6. Preview is local and uses the existing Jarvis WebView2 profile.
7. Package installation, server frameworks, database setup, arbitrary process execution, and elevation remain separate future milestones.
