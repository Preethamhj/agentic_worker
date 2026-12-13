using System.Windows;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Jarvis.UI;

/// <summary>Main WPF task, evidence, audit history, and read-only settings surface.</summary>
public partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(
        IntPtr hwnd,
        int attribute,
        ref int attributeValue,
        int attributeSize);

    /// <summary>Creates the UI around the shared orchestration host view model.</summary>
    public MainWindow(MainWindowViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        DataContext = viewModel;
        BrowserWorkspace.ChatPlanner = (text, page, token) => viewModel.PlanBrowserChatAsync(text, page, token);
        BrowserWorkspace.ChatAuthorizer = (query, token) => viewModel.AuthorizeBrowserSearchAsync(query, token);
        BrowserWorkspace.ChatLinkAuthorizer = (disclosure, link, tabId, token) =>
            viewModel.AuthorizeBrowserLinkAsync(disclosure, link, tabId, token);
        BrowserWorkspace.SetupProcedurePlanner = (packageId, instruction, projection, token) =>
            viewModel.PlanSetupProcedureAsync(packageId, instruction, projection, token);
        BrowserWorkspace.SetupProcedureExecutor = (packageId, token) =>
            viewModel.ExecuteSetupPackageAsync(packageId, token);
        BrowserWorkspace.ChatAuthority = () => viewModel.BrowserAuthority;
    }

    private async void PromptInput_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && Keyboard.Modifiers != ModifierKeys.Shift)
        {
            e.Handled = true;
            await SubmitPromptAsync();
        }
    }

    private async void CopySelectedSession_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.SelectedAgentSession is { } session)
            Clipboard.SetText(session.GetCopyText());
    }

    private void CopyEvidence_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.Task is null)
            return;
        var lines = new List<string>();
        foreach (var reason in _viewModel.Task.Reasons)
            lines.Add($"Verifier reason: {reason}");
        foreach (var diagnostic in _viewModel.Task.ExecutorDiagnostics)
            lines.Add(diagnostic);
        Clipboard.SetText(string.Join(Environment.NewLine, lines));
    }

    private void CopyTaskSummary_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.SelectedAgentSession is { } session)
        {
            Clipboard.SetText(session.GetCopyText());
            return;
        }
        if (_viewModel.Task is not null)
            Clipboard.SetText(
                $"Task: {_viewModel.Task.TaskId}{Environment.NewLine}" +
                $"State: {_viewModel.Task.FinalState}{Environment.NewLine}" +
                $"Result: {_viewModel.Task.FinalMessage}{Environment.NewLine}" +
                $"Message: {_viewModel.Task.StatusMessage}");
    }

    private async Task SubmitPromptAsync()
    {
        await RunTaskCoreAsync();
    }

    private async void RunTask_Click(object sender, RoutedEventArgs e)
    {
        await RunTaskCoreAsync();
    }

    private async Task RunTaskCoreAsync()
    {
        if (BrowserPromptParser.TryParseSearch(PromptInput.Text, out var query))
        {
            BrowserTab.IsSelected = true;
            BrowserWorkspace.ShowStatus("Preparing a Google search with the local Ollama model...");
            var search = await _viewModel.PrepareBrowserSearchAsync(query);
            if (search.Address is not null)
            {
                if (await BrowserWorkspace.OpenInNewTabAsync(search.Address))
                    BrowserWorkspace.ShowStatus(search.StatusMessage ?? "Google results opened. Choose a result.");
                return;
            }

            BrowserWorkspace.ShowStatus(search.StatusMessage ?? "The browser search could not be prepared.");
            return;
        }

        if (BrowserPromptParser.TryParse(PromptInput.Text, out var target))
        {
            BrowserTab.IsSelected = true;
            BrowserWorkspace.ShowStatus(BrowserAddressPolicy.LooksLikeExplicitAddress(target)
                ? "Opening the requested website..."
                : "Resolving the requested website with the local Ollama model...");
            var address = await _viewModel.ResolveBrowserTargetAsync(target);
            if (address is not null)
            {
                await BrowserWorkspace.OpenInNewTabAsync(address);
                return;
            }

            BrowserWorkspace.ShowStatus(_viewModel.ErrorMessage ?? "The browser request could not be resolved.");
            return;
        }

        await _viewModel.RunPromptAsync(PromptInput.Text);
        if (_viewModel.MailResults.Count > 0
            || GmailPromptParser.TryParse(PromptInput.Text, out _)
            || GmailPromptParser.IsExplainPrompt(PromptInput.Text))
            MailTab.IsSelected = true;
    }

    private async void BuildWebsite_Click(object sender, RoutedEventArgs e)
    {
        BuildTab.IsSelected = true;
        await _viewModel.RunBuildAsync(BuildPromptInput.Text);
    }

    private async void OpenBuildPreview_Click(object sender, RoutedEventArgs e)
    {
        BrowserTab.IsSelected = true;
        await BrowserWorkspace.OpenLocalBuildPreviewAsync();
    }

    private async void ExplainMail_Click(object sender, RoutedEventArgs e)
    {
        await _viewModel.ExplainSelectedMailAsync();
    }

    private void CancelAllSessions_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.CancelAllTasks();
    }

    private void CancelTask_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.CancelCurrentTask();
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (_viewModel.GoogleAccount is { } googleAccount)
            await googleAccount.LoadAsync();

        ApplyWindowsBackdrop();
        var fade = new DoubleAnimation
        {
            From = 0,
            To = 1,
            Duration = TimeSpan.FromMilliseconds(280),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        BeginAnimation(OpacityProperty, fade);
    }

    private void ApplyWindowsBackdrop()
    {
        var handle = new WindowInteropHelper(this).EnsureHandle();
        var darkMode = 1;
        _ = DwmSetWindowAttribute(handle, 20, ref darkMode, sizeof(int));
        var rounded = 2;
        _ = DwmSetWindowAttribute(handle, 33, ref rounded, sizeof(int));
        Background = (Brush)FindResource("AppBackgroundBrush");
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
            DragMove();
    }

    private void Minimize_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void Maximize_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private async void ConnectGoogle_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.GoogleAccount is { } googleAccount)
            await googleAccount.ConnectAsync();
    }

    private async void DisconnectGoogle_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.GoogleAccount is { } googleAccount)
            await googleAccount.DisconnectAsync();
    }

    private async void RefreshCalendar_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.GoogleWorkspace is { } workspace)
            await workspace.LoadCalendarAsync();
    }

    private async void RefreshGmail_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.GoogleWorkspace is { } workspace)
            await workspace.LoadGmailAsync();
    }
}
