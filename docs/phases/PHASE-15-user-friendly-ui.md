# Phase 15: User-friendly workspace UI

## Summary

Reworked the WPF workspace for clearer navigation and session management.

- Added left-side tab navigation.
- Made Sessions the primary workspace view.
- Replaced the dense sessions table with selectable session cards.
- Added Copy session, Copy summary, and Copy evidence actions.
- Kept prompt and output fields native copy/paste compatible.
- Added Enter-to-submit and Shift+Enter for a new prompt line.

## Files changed

- `windows-host/src/Jarvis.UI/MainWindow.xaml`
- `windows-host/src/Jarvis.UI/MainWindow.xaml.cs`
- `windows-host/src/Jarvis.UI/MainWindowViewModel.cs`
- `windows-host/src/Jarvis.UI/ViewModels/TaskViewModel.cs`
- `windows-host/tests/Jarvis.UI.Tests/MainWindowViewModelTests.cs`
- `docs/STATUS.md`
