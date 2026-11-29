# Phase 11: Browser knowledge-space collection foundation

## Summary

Implemented the first, non-crawling knowledge-space domain boundary. A user can
create a named collection only from unique, currently disclosed visible link
IDs, with bounded page and depth limits. No browser restriction was removed.

## Files added

- `windows-host/src/Jarvis.Browser.Core/BrowserKnowledgeSpace.cs`
- `windows-host/tests/Jarvis.UI.Tests/BrowserKnowledgeSpaceTests.cs`
- `docs/architecture/adr/ADR-0018-browser-knowledge-space-collection.md`

## Tests and checks

- `dotnet build windows-host/src/Jarvis.Browser.Core/Jarvis.Browser.Core.csproj -c Release --no-restore --disable-build-servers -m:1`: **passed**, 0 warnings, 0 errors.
- Focused `BrowserKnowledgeSpaceTests` were written first. The UI test project
  rebuild did not complete within the 30-second command observation cap because
  it builds the full UI dependency chain; the test result is **not verified**.
- `git diff --check` for the new C# files: passed.
- Full `scripts/check-all.ps1`: not run; it includes owner-operated
  real-scheduler tests and may exceed the five-minute command limit. CI: not checked.

## Decisions and limitations

The default future import limit is 25 pages at depth 1, while the domain allows
an explicit maximum of 200 pages and depth 2. The record is not yet persisted
or exposed in the WPF UI. It deliberately does not crawl, extract, index,
embed, disclose content, or answer questions. Those are separate phases with
their own consent, storage, privacy, and retrieval contracts.

## Reproduce

```powershell
dotnet build windows-host\src\Jarvis.Browser.Core\Jarvis.Browser.Core.csproj -c Release --no-restore --disable-build-servers -m:1
dotnet test windows-host\tests\Jarvis.UI.Tests\Jarvis.UI.Tests.csproj -c Release --no-restore --disable-build-servers -m:1 --filter FullyQualifiedName~BrowserKnowledgeSpaceTests
```
