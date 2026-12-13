using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Jarvis.Browser.Core;
using Jarvis.UI.Browser;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Jarvis.UI;

/// <summary>Hosts user-operated WebView2 tabs in a profile dedicated to Jarvis.</summary>
public partial class BrowserWorkspace : UserControl
{
    private readonly Dictionary<TabItem, IBrowserTab> _browserTabs = [];
    private readonly Dictionary<TabItem, TextBlock> _tabTitles = [];
    private readonly Dictionary<WebView2, (TabItem Tab, Button CloseButton)> _initializingViews = [];
    private readonly SemaphoreSlim _tabCreationGate = new(1, 1);
    private WebView2BrowserRuntime? _runtime;
    private Window? _ownerWindow;
    private CancellationTokenSource? _observationCancellation;
    private long _observationVersion;
    private bool _initialTabCreated;
    private bool _initializing;
    private bool _agentTabAttachmentExpected;
    private TabItem? _expectedAgentSelection;
    private WebView2BrowserTab? _agentDestination;
    private BrowserPageDisclosure? _knowledgeSpaceDisclosure;
    private readonly List<BrowserKnowledgeSpace> _knowledgeSpaces = [];
    private BrowserKnowledgeSpace? _activeKnowledgeSpace;
    private CancellationTokenSource? _setupCancellation;
    private string? _setupPlanPackageId;
    private TcpListener? _previewListener;
    private CancellationTokenSource? _previewCancellation;
    private string? _previewProjectPath;

    /// <summary>Creates the browser workspace.</summary>
    public BrowserWorkspace()
    {
        InitializeComponent();
    }

    private Task EnsurePreviewServerAsync(string projectPath)
    {
        if (_previewListener is not null
            && string.Equals(_previewProjectPath, projectPath, StringComparison.OrdinalIgnoreCase))
        {
            return Task.CompletedTask;
        }

        StopPreviewServer();
        var listener = new TcpListener(IPAddress.Loopback, 8001);
        listener.Start();
        _previewListener = listener;
        _previewProjectPath = projectPath;
        _previewCancellation = new CancellationTokenSource();
        _ = ServePreviewAsync(listener, projectPath, _previewCancellation.Token);
        return Task.CompletedTask;
    }

    private void StopPreviewServer()
    {
        _previewCancellation?.Cancel();
        _previewCancellation?.Dispose();
        _previewCancellation = null;
        if (_previewListener is not null)
        {
            try
            {
                _previewListener.Stop();
            }
            finally
            {
                _previewListener = null;
            }
        }
        _previewProjectPath = null;
    }

    private static async Task ServePreviewAsync(
        TcpListener listener,
        string projectPath,
        CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                using var client = await listener.AcceptTcpClientAsync(cancellationToken);
                await using var stream = client.GetStream();
                var requestBuffer = new byte[4096];
                var read = await stream.ReadAsync(requestBuffer.AsMemory(0, requestBuffer.Length), cancellationToken);
                if (read == 0)
                    continue;
                var request = Encoding.ASCII.GetString(requestBuffer, 0, read);
                var firstLine = request.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
                var parts = firstLine?.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                var method = parts?.ElementAtOrDefault(0);
                var target = parts?.ElementAtOrDefault(1);
                if (!string.Equals(method, "GET", StringComparison.OrdinalIgnoreCase))
                {
                    await WritePreviewResponseAsync(stream, 405, "text/plain; charset=utf-8",
                        Encoding.UTF8.GetBytes("Method not allowed"), cancellationToken);
                    continue;
                }

                var relative = "/";
                if (!string.IsNullOrEmpty(target)
                    && Uri.TryCreate(target, UriKind.Relative, out var requestUri))
                {
                    relative = Uri.UnescapeDataString(requestUri.OriginalString.Split('?', 2)[0]);
                }
                relative = relative.TrimStart('/');
                if (string.IsNullOrEmpty(relative))
                    relative = "index.html";
                relative = relative.Replace('/', Path.DirectorySeparatorChar);
                var filePath = Path.GetFullPath(Path.Combine(projectPath, relative));
                var projectPrefix = Path.TrimEndingDirectorySeparator(projectPath) + Path.DirectorySeparatorChar;
                if (!filePath.StartsWith(projectPrefix, StringComparison.OrdinalIgnoreCase)
                    || !File.Exists(filePath))
                {
                    await WritePreviewResponseAsync(stream, 404, "text/plain; charset=utf-8",
                        Encoding.UTF8.GetBytes("Not found"), cancellationToken);
                    continue;
                }

                await using var file = new FileStream(
                    filePath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite,
                    1024 * 64,
                    useAsync: true);
                var body = new byte[checked((int)file.Length)];
                await file.ReadExactlyAsync(body, cancellationToken);
                await WritePreviewResponseAsync(stream, 200, GetPreviewContentType(filePath), body, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (SocketException)
            {
                break;
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    private static async Task WritePreviewResponseAsync(
        NetworkStream stream,
        int statusCode,
        string contentType,
        byte[] body,
        CancellationToken cancellationToken)
    {
        var statusText = statusCode switch
        {
            200 => "OK",
            404 => "Not Found",
            405 => "Method Not Allowed",
            _ => "Error"
        };
        var headers = Encoding.ASCII.GetBytes(
            $"HTTP/1.1 {statusCode} {statusText}\r\n"
            + $"Content-Type: {contentType}\r\n"
            + $"Content-Length: {body.Length}\r\n"
            + "Cache-Control: no-store\r\n"
            + "Connection: close\r\n"
            + "\r\n");
        await stream.WriteAsync(headers, cancellationToken);
        await stream.WriteAsync(body, cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }

    private static string GetPreviewContentType(string filePath) =>
        Path.GetExtension(filePath).ToLowerInvariant() switch
        {
            ".html" => "text/html; charset=utf-8",
            ".css" => "text/css; charset=utf-8",
            ".js" => "application/javascript; charset=utf-8",
            ".json" => "application/json; charset=utf-8",
            ".svg" => "image/svg+xml",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".gif" => "image/gif",
            ".ico" => "image/x-icon",
            _ => "application/octet-stream"
        };

    /// <summary>Opens a validated web address in a new browser tab.</summary>
    public async Task<bool> OpenInNewTabAsync(Uri address)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (!BrowserAddressPolicy.TryNormalize(address.AbsoluteUri, out var normalized, out var error)
            || normalized is null)
        {
            ShowStatus($"Browser navigation rejected: {error}");
            return false;
        }

        return await CreateTabAsync(normalized);
    }

    /// <summary>Opens an existing static-build entry file from the fixed Jarvis Build root.</summary>
    public async Task<bool> OpenLocalBuildPreviewAsync(string projectId = "jarvis-site")
    {
        if (projectId.Length < 1
            || projectId.Length > 64
            || projectId.Any(character =>
                !((character >= 'a' && character <= 'z')
                  || (character >= '0' && character <= '9')
                  || character == '-')))
        {
            ShowStatus("The build project ID is invalid.");
            return false;
        }
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var projectPath = Path.GetFullPath(Path.Combine(localAppData, "Jarvis", "Build", projectId));
        var entryPath = Path.Combine(projectPath, "index.html");
        if (!File.Exists(entryPath))
        {
            ShowStatus("The static build entry file does not exist yet.");
            return false;
        }
        var projectPrefix = Path.TrimEndingDirectorySeparator(projectPath) + Path.DirectorySeparatorChar;
        if (!entryPath.StartsWith(projectPrefix, StringComparison.OrdinalIgnoreCase))
        {
            ShowStatus("The build preview is outside the isolated project root.");
            return false;
        }
        try
        {
            await EnsurePreviewServerAsync(projectPath);
            ShowStatus("Local build preview available at http://127.0.0.1:8001/");
            return await CreateTabAsync(new Uri("http://127.0.0.1:8001/"));
        }
        catch (Exception exception)
        {
            ShowStatus($"Local build preview could not start: {exception.Message}");
            return false;
        }
    }

    /// <summary>Displays a status message in the browser workspace.</summary>
    public void ShowStatus(string message) =>
        StatusText.Text = string.IsNullOrWhiteSpace(message) ? "Ready." : message;

    private async void CaptureKnowledgeLinks_Click(object sender, RoutedEventArgs e)
    {
        if (GetSelectedBrowserTab() is not WebView2BrowserTab tab || tab.State.IsLoading || tab.State.Address is null)
        {
            ShowStatus("Open a website and wait for it to finish loading before choosing links.");
            return;
        }

        try
        {
            var observation = await tab.ObserveAsync(isActive: true);
            _knowledgeSpaceDisclosure = BrowserPageDisclosure.Create(observation);
            KnowledgeLinkList.ItemsSource = _knowledgeSpaceDisclosure.Links;
            ShowStatus($"Choose up to {BrowserKnowledgeSpace.DefaultMaximumPages} visible links for this collection. No page content was sent or stored.");
        }
        catch (Exception exception)
        {
            _knowledgeSpaceDisclosure = null;
            KnowledgeLinkList.ItemsSource = null;
            ShowStatus($"Links could not be captured safely: {exception.Message}");
        }
    }

    private void CreateKnowledgeSpace_Click(object sender, RoutedEventArgs e)
    {
        if (_knowledgeSpaceDisclosure is null)
        {
            ShowStatus("Capture the current page's visible links first.");
            return;
        }

        try
        {
            var selectedIds = KnowledgeLinkList.SelectedItems.OfType<BrowserDisclosureLink>()
                .Select(link => link.Id)
                .ToArray();
            var knowledgeSpace = BrowserKnowledgeSpace.Create(
                KnowledgeSpaceNameInput.Text,
                _knowledgeSpaceDisclosure,
                selectedIds,
                new WorkspaceKnowledgeSpaceClock());
            _knowledgeSpaces.Add(knowledgeSpace);
            _activeKnowledgeSpace = knowledgeSpace;
            ShowStatus($"Created \"{knowledgeSpace.Name}\" with {knowledgeSpace.Seeds.Count} selected link(s). Review and confirm before importing content.");
            KnowledgeLinkList.SelectedItems.Clear();
        }
        catch (Exception exception)
        {
            ShowStatus($"Collection was not created: {exception.Message}");
        }
    }

    private async void ImportKnowledgeSpace_Click(object sender, RoutedEventArgs e)
    {
        var knowledgeSpace = _activeKnowledgeSpace;
        if (knowledgeSpace is null)
        {
            ShowStatus("Create a collection before importing content.");
            return;
        }

        var owner = Window.GetWindow(this);
        var confirmation = "Jarvis will open only the selected links in new browser tabs and save filtered visible text locally in this session. "
            + "No page content will be sent to Ollama. Continue?";
        var decision = owner is null
            ? MessageBox.Show(confirmation, "Confirm collection import", MessageBoxButton.YesNo, MessageBoxImage.Warning)
            : MessageBox.Show(owner, confirmation, "Confirm collection import", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (decision != MessageBoxResult.Yes)
        {
            ShowStatus("Collection import was cancelled. No pages were opened or stored.");
            return;
        }

        var imported = 0;
        var skipped = 0;
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        foreach (var seed in knowledgeSpace.Seeds)
        {
            if (knowledgeSpace.Documents.Any(document => document.SourceFingerprint == seed.TargetFingerprint))
                continue;
            WebView2BrowserTab? targetTab = null;
            ShowStatus($"Importing {imported + skipped + 1} of {knowledgeSpace.Seeds.Count}: {seed.Label}");
            if (!await CreateTabAsync(seed.Target, cancellationToken: cancellation.Token, onCreated: tab => targetTab = tab)
                || targetTab is null)
            {
                skipped++;
                continue;
            }

            try
            {
                await WaitForImportPageAsync(targetTab, seed.Target, cancellation.Token);
                var observation = await targetTab.ObserveAsync(isActive: true, cancellationToken: cancellation.Token);
                var disclosure = BrowserPageDisclosure.Create(observation);
                knowledgeSpace.AddDocument(seed, disclosure, new WorkspaceKnowledgeSpaceClock());
                imported++;
            }
            catch (Exception)
            {
                skipped++;
            }
        }

        ShowStatus($"Import complete for \"{knowledgeSpace.Name}\": {imported} page(s) captured locally, {skipped} skipped. No content was sent to Ollama.");
    }

    private void AskKnowledgeSpace_Click(object sender, RoutedEventArgs e)
    {
        if (_activeKnowledgeSpace is null)
        {
            KnowledgeAnswerOutput.Text = "Create and import a collection first.";
            return;
        }
        try
        {
            var results = _activeKnowledgeSpace.Search(KnowledgeQuestionInput.Text);
            KnowledgeAnswerOutput.Text = results.Count == 0
                ? "I could not find supporting content in the imported pages."
                : string.Join("\n\n", results.Select(result => $"Source: {result.SourceLabel}\n{result.Excerpt}"));
        }
        catch (Exception exception)
        {
            KnowledgeAnswerOutput.Text = $"Question could not be searched: {exception.Message}";
        }
    }

    private static async Task WaitForImportPageAsync(
        WebView2BrowserTab tab,
        Uri expectedAddress,
        CancellationToken cancellationToken)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(25);
        while (tab.State.IsLoading || tab.State.Address is null)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (DateTimeOffset.UtcNow >= deadline)
                throw new TimeoutException("The selected page did not finish loading in time.");
            await Task.Delay(200, cancellationToken);
        }

        if (!Uri.Compare(tab.State.Address, expectedAddress, UriComponents.AbsoluteUri,
                UriFormat.SafeUnescaped, StringComparison.OrdinalIgnoreCase).Equals(0))
            throw new InvalidOperationException("The selected page redirected, so it was not imported.");
    }

    private async void BrowserWorkspace_Loaded(object sender, RoutedEventArgs e)
    {
        _ownerWindow ??= Window.GetWindow(this);
        if (_ownerWindow is not null)
        {
            _ownerWindow.Closed -= OwnerWindow_Closed;
            _ownerWindow.Closed += OwnerWindow_Closed;
        }

        if (_initialTabCreated || _initializing)
            return;

        _initializing = true;
        try
        {
            _initialTabCreated = await CreateTabAsync(null, onlyIfEmpty: true);
        }
        finally
        {
            _initializing = false;
        }
    }

    private void BrowserWorkspace_Unloaded(object sender, RoutedEventArgs e)
    {
        _chatCancellation?.Cancel();
        StopPreviewServer();
        foreach (var tab in _browserTabs.Values.OfType<WebView2BrowserTab>())
            tab.InvalidateSearchObservation();
        ClearSnapshot("Snapshot cleared. Select Inspect page to capture the selected tab.");
    }

    private async void NewTab_Click(object sender, RoutedEventArgs e) =>
        await CreateTabAsync(null);

    private async void Navigate_Click(object sender, RoutedEventArgs e) =>
        await NavigateCurrentAsync();

    private async void AddressInput_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;

        e.Handled = true;
        await NavigateCurrentAsync();
    }

    private async void Back_Click(object sender, RoutedEventArgs e) =>
        await RunOnSelectedTabAsync(tab => tab.GoBackAsync());

    private async void Forward_Click(object sender, RoutedEventArgs e) =>
        await RunOnSelectedTabAsync(tab => tab.GoForwardAsync());

    private async void Refresh_Click(object sender, RoutedEventArgs e) =>
        await RunOnSelectedTabAsync(tab => tab.RefreshAsync());

    private async void CloseTab_Click(object sender, RoutedEventArgs e)
    {
        if (BrowserTabs.SelectedItem is not TabItem tab)
            return;

        await CloseTabAsync(tab);
        if (BrowserTabs.Items.Count == 0)
            await CreateTabAsync(null);
    }

    private async void BrowserTabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, BrowserTabs))
            return;

        if (e.RemovedItems.Count > 0
            && !(e.AddedItems.Count == 1 && ReferenceEquals(e.AddedItems[0], _expectedAgentSelection)))
            _chatCancellation?.Cancel();
        foreach (var oldTab in e.RemovedItems.OfType<TabItem>())
        {
            if (_browserTabs.TryGetValue(oldTab, out var previousTab) && previousTab is WebView2BrowserTab nativeTab)
                nativeTab.InvalidateSearchObservation();
        }
        ClearSnapshot("Select Inspect page to capture the selected tab.");
        var tab = GetSelectedBrowserTab();
        if (tab is not null && _runtime is not null)
        {
            try
            {
                await _runtime.ActivateTabAsync(tab.Id);
            }
            catch (Exception exception)
            {
                ShowStatus($"Could not activate browser tab: {exception.Message}");
            }
        }

        AddressInput.Text = tab?.State.Address?.AbsoluteUri ?? string.Empty;
        UpdateNavigationButtons(tab);
    }

    /// <summary>Planner supplied by the host; receives only a user-approved safe page projection.</summary>
    public Func<string, Jarvis.Contracts.BrowserPageContextDto, CancellationToken, Task<Jarvis.Contracts.BrowserPlanResponseDto>>? ChatPlanner { get; set; }

    /// <summary>Plans a catalog setup procedure only after exact page disclosure approval.</summary>
    public Func<string, string, string, CancellationToken, Task<Jarvis.Contracts.SetupProcedureResponseDto>>? SetupProcedurePlanner { get; set; }
    public Func<string, CancellationToken, Task<Jarvis.Core.TaskOrchestratorResult>>? SetupProcedureExecutor { get; set; }

    /// <summary>Approval and signing path supplied by the host for planned searches.</summary>
    public Func<string, CancellationToken, Task<Jarvis.Composition.BrowserActionAuthorizationResult>>? ChatAuthorizer { get; set; }

    /// <summary>Approval and signing path supplied by the host for a selected page link.</summary>
    public Func<BrowserPageDisclosure, BrowserDisclosureLink, BrowserTabId, CancellationToken,
        Task<Jarvis.Composition.BrowserActionAuthorizationResult>>? ChatLinkAuthorizer { get; set; }

    /// <summary>Supplies the active authority used to consume the signed record and verify the result.</summary>
    public Func<Jarvis.Composition.BrowserActionAuthority?>? ChatAuthority { get; set; }

    private async Task<string> RunApprovedSearchAsync(
        Jarvis.Contracts.AuthorizationRecordDto record,
        BrowserPageDisclosure disclosure,
        CancellationToken cancellationToken)
    {
        var authority = ChatAuthority?.Invoke();
        if (authority is null || GetSelectedBrowserTab() is not WebView2BrowserTab tab)
            return "No browser tab or authority is available, so nothing was done.";
        if (tab.State.Address is null || tab.State.IsLoading)
            return "Open a page and wait for it to finish loading first; nothing was done.";

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        using var linkedCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        try
        {
            var current = await tab.ObserveAsync(isActive: true, linkedCancellation.Token);
            if (!disclosure.IsPageCurrent(current))
                return "The page changed after disclosure approval. Inspect it again; nothing was done.";

            var baseline = await authority.BeginSearchVerificationAsync(tab.EvidenceSource, linkedCancellation.Token);
            var consumed = authority.ConsumeSearch(record);
            await tab.SubmitSearchAsync(consumed.Query, linkedCancellation.Token);
            var result = await authority.VerifySearchAsync(record, tab.EvidenceSource, baseline, linkedCancellation.Token);
            return result.Status switch
            {
                "VERIFIED" => "Verified from the browser's own address: the search page loaded with your query.",
                "FAILED" => $"Not verified (FAILED): {string.Join(' ', result.Reasons)}",
                _ => $"Could not confirm (ESCALATE): {string.Join(' ', result.Reasons)} Please check the page yourself."
            };
        }
        catch (OperationCanceledException)
        {
            return "The search timed out or was cancelled; it was not verified.";
        }
        catch (Exception exception)
        {
            return $"The search did not run ({exception.GetType().Name}: {exception.Message}). It was not verified.";
        }
    }

    private async Task<string> RunApprovedLinkAsync(
        Jarvis.Contracts.AuthorizationRecordDto record,
        BrowserPageDisclosure disclosure,
        BrowserDisclosureLink link,
        CdpLinkObserver observer,
        CdpBoundObservation captured,
        WebView2BrowserTab tab,
        CancellationToken cancellationToken)
    {
        var authority = ChatAuthority?.Invoke();
        if (authority is null || _runtime is null || !ReferenceEquals(GetSelectedBrowserTab(), tab))
            return "No browser tab or authority is available, so nothing was done.";
        if (tab.State.Address is null || tab.State.IsLoading)
            return "Open a page and wait for it to finish loading first; nothing was done.";

        try
        {
            WebView2BrowserTab? destination = null;
            var evidence = _runtime.CreateLinkEvidenceSource(tab, () => destination);
            var baseline = await authority.BeginOpenLinkVerificationAsync(evidence, cancellationToken);
            if (!await CreateTabAsync(null, cancellationToken: cancellationToken, agentInitiated: true,
                    onCreated: created => destination = created))
            {
                cancellationToken.ThrowIfCancellationRequested();
                return "The destination tab could not be created; nothing was opened.";
            }
            if (destination is null || !ReferenceEquals(GetSelectedBrowserTab(), destination))
                throw new InvalidOperationException("The selected browser tab changed before the link could open.");
            _agentDestination = destination;
            var destinationGeneration = destination.NavigationGeneration;
            await tab.OpenAuthorizedLinkAsync(disclosure, link, () => authority.ConsumeOpenLink(record),
                observer, captured, destination,
                () => ReferenceEquals(GetSelectedBrowserTab(), destination)
                    && destination.NavigationGeneration == destinationGeneration, cancellationToken);
            var result = await authority.VerifyOpenLinkAsync(record, evidence, baseline, cancellationToken);
            return result.Status switch
            {
                "VERIFIED" => $"Verified from the browser's own address: the approved link on {link.Target.Host} opened.",
                "FAILED" => $"Not verified (FAILED): {string.Join(' ', result.Reasons)}",
                _ => $"Could not confirm (ESCALATE): {string.Join(' ', result.Reasons)} Please check the page yourself."
            };
        }
        catch (OperationCanceledException)
        {
            return "Opening the link was cancelled or timed out; the result was not verified.";
        }
        catch (Exception exception)
        {
            return $"The link action encountered an error ({exception.GetType().Name}: {exception.Message}). "
                + "Its result was not verified; check the browser before retrying.";
        }
        finally
        {
            _agentDestination = null;
        }
    }

    private CancellationTokenSource? _chatCancellation;

    private void ChatInput_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;
        e.Handled = true;
        SendChat();
    }

    private void ChatSend_Click(object sender, RoutedEventArgs e) => SendChat();

    private void ChatCancel_Click(object sender, RoutedEventArgs e) => _chatCancellation?.Cancel();

    private void SetupCancel_Click(object sender, RoutedEventArgs e) =>
        _setupCancellation?.Cancel();

    private async void SetupExecute_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_setupPlanPackageId))
        {
            SetupTranscript.AppendText("Jarvis: Review a typed setup plan before execution.\n\n");
            return;
        }
        if (SetupProcedureExecutor is null)
        {
            SetupTranscript.AppendText("Jarvis: Setup execution is unavailable.\n\n");
            return;
        }

        var owner = Window.GetWindow(this);
        var decision = owner is null
            ? MessageBox.Show(
                $"Execute the reviewed catalog setup plan for package '{_setupPlanPackageId}'? This may download and extract files under the current user's Jarvis Tools root and may update the user PATH.",
                "Approve catalog setup execution",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning)
            : MessageBox.Show(
                owner,
                $"Execute the reviewed catalog setup plan for package '{_setupPlanPackageId}'? This may download and extract files under the current user's Jarvis Tools root and may update the user PATH.",
                "Approve catalog setup execution",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
        if (decision != MessageBoxResult.Yes)
        {
            SetupTranscript.AppendText("Jarvis: Setup execution declined. No catalog operation was started.\n\n");
            return;
        }

        SetupSendButton.IsEnabled = false;
        SetupExecuteButton.IsEnabled = false;
        try
        {
            SetupTranscript.AppendText("Jarvis: Starting separately approved typed catalog operations...\n");
            using var cancellation = new CancellationTokenSource(TimeSpan.FromMinutes(30));
            var result = await SetupProcedureExecutor(_setupPlanPackageId, cancellation.Token);
            SetupTranscript.AppendText(
                $"Jarvis: Setup final state: {result.FinalState}. {result.StatusMessage}\n\n");
        }
        catch (OperationCanceledException)
        {
            SetupTranscript.AppendText("Jarvis: Setup execution was cancelled. Started operations may still take effect.\n\n");
        }
        catch (Exception exception)
        {
            SetupTranscript.AppendText($"Jarvis: Setup execution failed ({exception.GetType().Name}). No success was reported.\n\n");
        }
        finally
        {
            SetupSendButton.IsEnabled = true;
            SetupExecuteButton.IsEnabled = _setupPlanPackageId is not null;
            SetupTranscript.ScrollToEnd();
        }
    }

    private async void SetupSend_Click(object sender, RoutedEventArgs e)
    {
        var packageId = SetupPackageIdInput.Text.Trim();
        var instruction = SetupInstructionInput.Text.Trim();
        if (packageId.Length == 0)
        {
            SetupTranscript.AppendText("Jarvis: Enter a reviewed package catalog ID.\n\n");
            return;
        }
        if (instruction.Length == 0)
        {
            SetupTranscript.AppendText("Jarvis: Enter a setup instruction based on reviewed vendor documentation.\n\n");
            return;
        }
        if (SetupProcedurePlanner is null)
        {
            SetupTranscript.AppendText("Jarvis: Setup procedure planning is unavailable.\n\n");
            return;
        }
        if (GetSelectedBrowserTab() is not WebView2BrowserTab tab
            || tab.State.Address is null
            || tab.State.IsLoading)
        {
            SetupTranscript.AppendText("Jarvis: Open the official procedure page and wait for it to finish loading.\n\n");
            return;
        }

        using var cancellation = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        _setupCancellation = cancellation;
        SetupSendButton.IsEnabled = false;
        SetupCancelButton.IsEnabled = true;
        try
        {
            SetupTranscript.AppendText("Jarvis: Capturing a bounded procedure projection locally...\n");
            var observation = await tab.ObserveAsync(isActive: true, cancellation.Token);
            var disclosure = BrowserPageDisclosure.Create(observation);
            SetupTranscript.AppendText(
                "Jarvis: Exact setup procedure projection proposed for local Ollama:\n"
                + disclosure.FormatPreview()
                + "\n");
            var owner = Window.GetWindow(this);
            var decision = owner is null
                ? MessageBox.Show(
                    "Send this exact page projection and instruction to local Ollama to generate a typed setup plan?",
                    "Confirm setup procedure disclosure",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning)
                : MessageBox.Show(
                    owner,
                    "Send this exact page projection and instruction to local Ollama to generate a typed setup plan?",
                    "Confirm setup procedure disclosure",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
            if (decision != MessageBoxResult.Yes)
            {
                SetupTranscript.AppendText("Jarvis: Procedure disclosure declined. No setup operations were planned or run.\n\n");
                return;
            }

            var plan = await SetupProcedurePlanner(
                packageId,
                instruction,
                disclosure.FormatPreview(),
                cancellation.Token);
            if (plan.Status == "plan")
            {
                _setupPlanPackageId = plan.PackageId;
                SetupTranscript.AppendText("Jarvis: Typed catalog setup operations:\n");
                foreach (var step in plan.Steps)
                    SetupTranscript.AppendText($"  - {step.OperationId}: {step.Reason}\n");
                SetupTranscript.AppendText(
                    "Jarvis: No operation has been executed. Separate approval and signed authorization are required before each catalog operation.\n\n");
                SetupExecuteButton.IsEnabled = !string.IsNullOrWhiteSpace(plan.PackageId);
            }
            else
            {
                SetupTranscript.AppendText($"Jarvis: {plan.Message}\n\n");
            }
        }
        catch (OperationCanceledException)
        {
            SetupTranscript.AppendText("Jarvis: Setup procedure planning was cancelled. No operation was executed.\n\n");
        }
        catch (Exception exception)
        {
            SetupTranscript.AppendText($"Jarvis: Setup procedure planning failed ({exception.GetType().Name}). No operation was executed.\n\n");
        }
        finally
        {
            _setupCancellation = null;
            SetupSendButton.IsEnabled = true;
            SetupCancelButton.IsEnabled = false;
            SetupTranscript.ScrollToEnd();
        }
    }

    private async void SendChat()
    {
        var text = ChatInput.Text.Trim();
        if (text.Length == 0 || _chatCancellation is not null)
            return;
        ChatInput.Clear();
        ChatTranscript.AppendText($"You: {text}\n");
        if (ChatPlanner is null)
        {
            ChatTranscript.AppendText("Jarvis: The planner is not available.\n\n");
            return;
        }

        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(150));
        _chatCancellation = cancellation;
        ChatSendButton.IsEnabled = false;
        ChatCancelButton.IsEnabled = true;
        try
        {
            if (GetSelectedBrowserTab() is not WebView2BrowserTab tab
                || tab.State.Address is null
                || tab.State.IsLoading)
            {
                ChatTranscript.AppendText("Jarvis: Open a website and wait for it to finish loading. Nothing was sent.\n\n");
                return;
            }

            ChatTranscript.AppendText("Jarvis: Capturing a bounded snapshot locally...\n");
            ChatTranscript.ScrollToEnd();
            var observer = tab.CreateLinkObserver(() => ReferenceEquals(GetSelectedBrowserTab(), tab)
                || (_agentDestination is not null && ReferenceEquals(GetSelectedBrowserTab(), _agentDestination)));
            CdpBoundObservation? captured = null;
            ObservationResult observation;
            try
            {
                captured = await observer.CaptureWithRetryAsync(cancellation.Token);
                observation = captured.Observation;
            }
            catch (CdpLinkCaptureException exception)
            {
                ChatTranscript.AppendText(
                    $"Jarvis: Link actions are unavailable for this snapshot ({exception.Message}) "
                    + "Search may still be requested.\n");
                observation = await tab.ObserveAsync(ReferenceEquals(GetSelectedBrowserTab(), tab), cancellation.Token);
            }
            var disclosure = BrowserPageDisclosure.CreateLinksOnly(observation);
            var page = new Jarvis.Contracts.BrowserPageContextDto(
                disclosure.Title,
                disclosure.VisibleText,
                disclosure.Links.Select(link => new Jarvis.Contracts.BrowserPageLinkDto(link.Id, link.Label)).ToArray());
            ChatTranscript.AppendText(
                "Jarvis: Exact link projection proposed for local Ollama (no page text, URL or form values):\n"
                + disclosure.FormatPreview()
                + "\n");
            ChatTranscript.ScrollToEnd();
            var confirmMessage = "Send the exact link projection shown above, with your instruction, to local Ollama?";
            var owner = Window.GetWindow(this);
            var disclosureDecision = owner is null
                ? MessageBox.Show(confirmMessage, "Confirm page disclosure", MessageBoxButton.YesNo, MessageBoxImage.Warning)
                : MessageBox.Show(owner, confirmMessage, "Confirm page disclosure", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (disclosureDecision != MessageBoxResult.Yes)
            {
                ChatTranscript.AppendText("Jarvis: Page disclosure declined. Nothing was sent.\n\n");
                return;
            }

            cancellation.Token.ThrowIfCancellationRequested();
            ChatTranscript.AppendText("Jarvis: Disclosure approved. Planning the typed browser action...\n");
            ChatTranscript.ScrollToEnd();
            var plan = await ChatPlanner(text, page, cancellation.Token);
            if (plan.Status == "search" && plan.Query is not null)
            {
                if (ChatAuthorizer is null)
                {
                    ChatTranscript.AppendText("Jarvis: Authorization is not available, so nothing was done.\n\n");
                }
                else
                {
                    ChatTranscript.AppendText($"Jarvis: Planned search \"{plan.Query}\". Waiting for your approval...\n");
                    var authorization = await ChatAuthorizer(plan.Query, cancellation.Token);
                    if (authorization.Approved && authorization.Record is not null)
                    {
                        ChatTranscript.AppendText("Jarvis: Approved. Running the search on the page...\n");
                        ChatTranscript.AppendText(
                            $"Jarvis: {await RunApprovedSearchAsync(authorization.Record, disclosure, cancellation.Token)}\n\n");
                    }
                    else
                    {
                        ChatTranscript.AppendText($"Jarvis: Not approved: {authorization.Message}\n\n");
                    }
                }
            }
            else if (plan.Status == "open_link" && plan.LinkId is not null)
            {
                var link = disclosure.FindLink(plan.LinkId);
                if (link is null)
                {
                    ChatTranscript.AppendText("Jarvis: The proposed link is no longer in this page snapshot. Inspect the page again.\n\n");
                }
                else if (disclosure.IsAmbiguous(link))
                {
                    ChatTranscript.AppendText(
                        $"Jarvis: More than one different destination is labelled \"{link.Label}\". Please clarify which link you mean.\n\n");
                }
                else if (captured is null)
                {
                    ChatTranscript.AppendText("Jarvis: This link could not be safely bound. Inspect the page again before opening it.\n\n");
                }
                else if (ChatLinkAuthorizer is null)
                {
                    ChatTranscript.AppendText("Jarvis: Link authorization is not available, so nothing was done.\n\n");
                }
                else
                {
                    ChatTranscript.AppendText(
                        $"Jarvis: Proposed action: open [{link.Id}] \"{link.Label}\" on {link.Target.Host} in a new tab. Awaiting separate approval...\n");
                    var authorization = await ChatLinkAuthorizer(disclosure, link, tab.Id, cancellation.Token);
                    if (authorization.Approved && authorization.Record is not null)
                    {
                        ChatTranscript.AppendText("Jarvis: Approved and signed. Revalidating the link before opening...\n");
                        ChatTranscript.AppendText(
                            $"Jarvis: {await RunApprovedLinkAsync(authorization.Record, disclosure, link, observer, captured, tab, cancellation.Token)}\n\n");
                    }
                    else
                    {
                        ChatTranscript.AppendText($"Jarvis: Not approved: {authorization.Message}\n\n");
                    }
                }
            }
            else
            {
                ChatTranscript.AppendText($"Jarvis: {plan.Message}\n\n");
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            ChatTranscript.AppendText("Jarvis: Cancelled. Any action already started may still complete; no success was reported without verification.\n\n");
        }
        catch (InvalidOperationException exception)
        {
            ChatTranscript.AppendText($"Jarvis: Page disclosure blocked ({exception.Message}). Nothing was sent.\n\n");
        }
        catch (Exception exception)
        {
            ChatTranscript.AppendText($"Jarvis: Planning failed ({exception.GetType().Name}).\n\n");
        }
        finally
        {
            _chatCancellation = null;
            ChatSendButton.IsEnabled = true;
            ChatCancelButton.IsEnabled = false;
            ChatTranscript.ScrollToEnd();
        }
    }

    private void ClearSnapshot(string message)
    {
        _observationVersion++;
        _observationCancellation?.Cancel();
        _observationCancellation = null;
        _knowledgeSpaceDisclosure = null;
        KnowledgeLinkList.ItemsSource = null;
    }

    private sealed class WorkspaceKnowledgeSpaceClock : IKnowledgeSpaceClock
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
    }
    private async Task<bool> CreateTabAsync(
        Uri? initialAddress,
        bool onlyIfEmpty = false,
        CancellationToken cancellationToken = default,
        bool agentInitiated = false,
        Action<WebView2BrowserTab>? onCreated = null)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        var acquired = false;
        try
        {
            await _tabCreationGate.WaitAsync(timeout.Token);
            acquired = true;
            if (onlyIfEmpty && _browserTabs.Count > 0)
                return true;
            var runtime = GetOrCreateRuntime();
            _agentTabAttachmentExpected = agentInitiated;
            IBrowserTab browserTab;
            try
            {
                browserTab = await runtime.CreateTabAsync(timeout.Token);
            }
            finally
            {
                _agentTabAttachmentExpected = false;
            }
            if (browserTab is not WebView2BrowserTab nativeTab)
            {
                await runtime.CloseTabAsync(browserTab.Id);
                throw new InvalidOperationException("The configured browser runtime has no WPF tab presenter.");
            }

            var (tab, closeButton) = _initializingViews[nativeTab.Control];
            _initializingViews.Remove(nativeTab.Control);
            _browserTabs.Add(tab, browserTab);
            browserTab.StateChanged += BrowserTab_StateChanged;
            closeButton.IsEnabled = true;
            if (ReferenceEquals(BrowserTabs.SelectedItem, tab))
                await runtime.ActivateTabAsync(browserTab.Id);

            ConfigureWebView(tab, nativeTab.Control);
            onCreated?.Invoke(nativeTab);
            if (initialAddress is not null)
                await browserTab.NavigateAsync(initialAddress);
            else
                ShowStatus("Ready. Websites run in the dedicated Jarvis WebView2 profile.");
            _initialTabCreated = true;
            return true;
        }
        catch (OperationCanceledException)
        {
            ShowStatus("Browser tab initialization timed out. Check that the WebView2 Runtime is installed and try again.");
            return false;
        }
        catch (Exception exception)
        {
            ShowStatus($"Browser initialization or tab creation failed: {exception.Message}");
            return false;
        }
        finally
        {
            if (acquired)
                _tabCreationGate.Release();
        }
    }

    private Action AttachBrowserView(WebView2 view)
    {
        var tab = new TabItem { Content = view };
        var title = new TextBlock { Text = "New tab", VerticalAlignment = VerticalAlignment.Center };
        var header = new StackPanel { Orientation = Orientation.Horizontal };
        header.Children.Add(title);
        var closeButton = new Button
        {
            Content = "x",
            Padding = new Thickness(5, 0, 5, 0),
            Margin = new Thickness(8, 0, 0, 0),
            ToolTip = "Close tab",
            IsEnabled = false
        };
        closeButton.Click += async (_, _) =>
        {
            await CloseTabAsync(tab);
            if (BrowserTabs.Items.Count == 0)
                await CreateTabAsync(null);
        };
        header.Children.Add(closeButton);
        tab.Header = header;
        _initializingViews.Add(view, (tab, closeButton));
        _tabTitles.Add(tab, title);
        BrowserTabs.Items.Add(tab);
        if (_agentTabAttachmentExpected)
            _expectedAgentSelection = tab;
        try
        {
            BrowserTabs.SelectedItem = tab;
        }
        finally
        {
            _expectedAgentSelection = null;
        }

        return () =>
        {
            _initializingViews.Remove(view);
            _tabTitles.Remove(tab);
            BrowserTabs.Items.Remove(tab);
        };
    }

    private void ConfigureWebView(TabItem tab, WebView2 view)
    {
        var core = view.CoreWebView2
            ?? throw new InvalidOperationException("WebView2 did not initialize.");

        core.NavigationStarting += (_, args) =>
        {
            if (!BrowserAddressPolicy.IsWebAddress(args.Uri))
            {
                args.Cancel = true;
                ShowStatus("Blocked navigation: only HTTP and HTTPS websites are allowed.");
                return;
            }

            if (BrowserTabs.SelectedItem == tab)
            {
                AddressInput.Text = args.Uri;
                ShowStatus($"Loading {args.Uri}");
            }
        };
        core.NavigationCompleted += (_, args) =>
        {
            if (BrowserTabs.SelectedItem != tab)
                return;

            AddressInput.Text = view.Source?.AbsoluteUri ?? string.Empty;
            ShowStatus(args.IsSuccess
                ? "Page loaded."
                : $"Navigation failed: {args.WebErrorStatus}.");
            UpdateNavigationButtons(GetSelectedBrowserTab());
        };
        core.NewWindowRequested += OnNewWindowRequested;
        core.DownloadStarting += (_, args) =>
        {
            args.Cancel = true;
            if (BrowserTabs.SelectedItem == tab)
                ShowStatus("Downloads are disabled until a user-controlled download manager is implemented.");
        };
        core.PermissionRequested += (_, args) =>
        {
            args.State = CoreWebView2PermissionState.Deny;
            args.Handled = true;
            if (BrowserTabs.SelectedItem == tab)
                ShowStatus($"Site permission denied: {args.PermissionKind}.");
        };
    }

    private async void OnNewWindowRequested(
        object? sender,
        CoreWebView2NewWindowRequestedEventArgs args)
    {
        args.Handled = true;
        if (string.Equals(args.Uri, "about:blank", StringComparison.OrdinalIgnoreCase))
        {
            await CreateTabAsync(null);
            return;
        }

        if (!BrowserAddressPolicy.TryNormalize(args.Uri, out var address, out var error))
        {
            ShowStatus($"Blocked popup: {error}");
            return;
        }

        await CreateTabAsync(address);
    }

    private async Task NavigateCurrentAsync()
    {
        if (!BrowserAddressPolicy.TryNormalize(AddressInput.Text, out var address, out var error))
        {
            ShowStatus(error);
            return;
        }

        var tab = GetSelectedBrowserTab();
        if (tab is null)
        {
            await CreateTabAsync(address);
            return;
        }

        await RunOnSelectedTabAsync(browserTab => browserTab.NavigateAsync(address!));
    }

    private IBrowserTab? GetSelectedBrowserTab() =>
        BrowserTabs.SelectedItem is TabItem selected
        && _browserTabs.TryGetValue(selected, out var tab)
            ? tab
            : null;

    private void UpdateNavigationButtons(IBrowserTab? tab)
    {
        BackButton.IsEnabled = tab?.State.CanGoBack == true;
        ForwardButton.IsEnabled = tab?.State.CanGoForward == true;
    }

    private async Task CloseTabAsync(TabItem tab)
    {
        if (_initializingViews.Values.Any(entry => ReferenceEquals(entry.Tab, tab)))
        {
            ShowStatus("This tab is still initializing. Please wait.");
            return;
        }

        if (_browserTabs.Remove(tab, out var browserTab))
        {
            browserTab.StateChanged -= BrowserTab_StateChanged;
            if (_runtime is not null)
                await _runtime.CloseTabAsync(browserTab.Id);
        }

        _tabTitles.Remove(tab);
        BrowserTabs.Items.Remove(tab);
        UpdateNavigationButtons(GetSelectedBrowserTab());
    }

    private WebView2BrowserRuntime GetOrCreateRuntime()
    {
        if (_runtime is not null)
            return _runtime;

        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localAppData))
            throw new InvalidOperationException("The Windows local application-data folder is unavailable.");

        var profilePath = Path.Combine(localAppData, "Jarvis", "Browser", "Profile");
        return _runtime = new WebView2BrowserRuntime(profilePath, AttachBrowserView);
    }

    private async Task RunOnSelectedTabAsync(Func<IBrowserTab, Task> operation)
    {
        var tab = GetSelectedBrowserTab();
        if (tab is null)
            return;

        try
        {
            await operation(tab);
        }
        catch (Exception exception)
        {
            ShowStatus($"Browser operation failed: {exception.Message}");
        }
    }

    private void BrowserTab_StateChanged(object? sender, BrowserTabStateChangedEventArgs args)
    {
        if (sender is not IBrowserTab tab)
            return;

        var tabItem = _browserTabs.FirstOrDefault(entry => ReferenceEquals(entry.Value, tab)).Key;
        if (tabItem is null)
            return;

        var title = args.Current.Title;
        _tabTitles[tabItem].Text = title.Length > 40 ? $"{title[..37]}..." : title;
        if (ReferenceEquals(GetSelectedBrowserTab(), tab))
        {
            if ((!args.Previous.IsLoading && args.Current.IsLoading)
                || args.Previous.Address != args.Current.Address)
                ClearSnapshot("Page navigation changed. Select Inspect page to capture again.");
            AddressInput.Text = args.Current.Address?.AbsoluteUri ?? string.Empty;
            UpdateNavigationButtons(tab);
        }
    }

    private async void OwnerWindow_Closed(object? sender, EventArgs e)
    {
        ClearSnapshot("Browser closed.");
        if (_ownerWindow is not null)
            _ownerWindow.Closed -= OwnerWindow_Closed;
        if (_runtime is not null)
        {
            await _runtime.DisposeAsync();
            _runtime = null;
        }
    }
}
