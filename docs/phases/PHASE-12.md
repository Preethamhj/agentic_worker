# Phase 12: Knowledge-space collection UI

Browser now exposes a **Knowledge space** panel. On a loaded page, the user can
capture the filtered visible-link list, select specific labels, name a
collection, and create the bounded in-memory collection. URLs are not displayed
in the selection UI and no page content is fetched, stored, or sent to Ollama.

Validation: `dotnet build windows-host\src\Jarvis.UI\Jarvis.UI.csproj -c
Release --no-restore --disable-build-servers -m:1 --no-dependencies` passed
with 0 warnings and 0 errors. The full gate and CI were not run. The next phase
is explicit import consent plus browser-mediated page capture and local storage.
