[CmdletBinding()]
param(
    [int]$Reps = 1,
    [string]$Out = "",
    [string]$PromptsFile = "",
    [switch]$DryRun
)

$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path.TrimEnd("\")
if ($Reps -lt 1) { throw "-Reps must be at least 1." }
if ([string]::IsNullOrWhiteSpace($Out)) {
    $Out = Join-Path $env:LOCALAPPDATA ("Jarvis\benchmarks\single-agent-" + (Get-Date -Format "yyyyMMdd-HHmmss"))
}
$outRoot = [IO.Path]::GetFullPath($Out)
$repoPrefix = $repoRoot + "\"
if ($outRoot.Equals($repoRoot, [StringComparison]::OrdinalIgnoreCase) -or $outRoot.StartsWith($repoPrefix, [StringComparison]::OrdinalIgnoreCase)) {
    throw "Output path is inside the repository. Choose $env:LOCALAPPDATA or another external directory."
}
if ([string]::IsNullOrWhiteSpace($PromptsFile)) {
    $PromptsFile = Join-Path $PSScriptRoot "single-agent-benchmark-prompts.json"
}
$promptsPath = [IO.Path]::GetFullPath($PromptsFile)
$python = Join-Path $repoRoot "ai-server\.venv\Scripts\python.exe"
$settingsPath = Join-Path $repoRoot "config\settings.json"
$promptsObject = Get-Content -LiteralPath $promptsPath -Raw -Encoding UTF8 | ConvertFrom-Json
$prompts = @($promptsObject)
if ($prompts.Count -lt 1) { throw "The prompt matrix is empty." }

function Get-MemorySnapshot {
    $processes = @(
        Get-CimInstance Win32_Process -ErrorAction Stop |
            Where-Object { $_.Name -match "^(python\.exe|ollama.*\.exe)$" } |
            ForEach-Object {
                [ordered]@{
                    pid = [int]$_.ProcessId
                    name = [string]$_.Name
                    working_set_mb = [Math]::Round([long]$_.WorkingSetSize / 1MB, 2)
                    private_mb = [Math]::Round([long]$_.PrivatePageCount / 1MB, 2)
                }
            }
    )
    $os = Get-CimInstance Win32_OperatingSystem
    [ordered]@{
        at_unix_ms = [long][DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds()
        processes = $processes
        system_free_mb = [Math]::Round([long]$os.FreePhysicalMemory / 1024, 2)
        system_total_mb = [Math]::Round([long]$os.TotalVisibleMemorySize / 1024, 2)
    }
}

function Get-P95([double[]]$Values) {
    if ($Values.Count -eq 0) { return 0.0 }
    $sorted = @($Values | Sort-Object)
    $index = [Math]::Ceiling($sorted.Count * 0.95) - 1
    if ($index -lt 0) { $index = 0 }
    return [Math]::Round([double]$sorted[$index], 2)
}

function Get-Median([double[]]$Values) {
    if ($Values.Count -eq 0) { return 0.0 }
    $sorted = @($Values | Sort-Object)
    $middle = [int][Math]::Floor($sorted.Count / 2)
    if (($sorted.Count % 2) -eq 1) { return [Math]::Round([double]$sorted[$middle], 2) }
    return [Math]::Round((([double]$sorted[$middle - 1] + [double]$sorted[$middle]) / 2), 2)
}

function Get-FreeLoopbackPort {
    $listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
    $listener.Start()
    $port = ([Net.IPEndPoint]$listener.LocalEndpoint).Port
    $listener.Stop()
    return [int]$port
}

function Get-OllamaPs {
    try {
        $result = Invoke-RestMethod -Uri "http://127.0.0.1:11434/api/ps" -TimeoutSec 10
        return [object]$result.models
    } catch {
        return @()
    }
}

if ($DryRun) {
    Write-Host "DRY RUN: prompt matrix=$promptsPath"
    Write-Host "DRY RUN: repetitions=$Reps"
    Write-Host "DRY RUN: output=$outRoot"
    Write-Host "DRY RUN: would start one isolated loopback AI-server process."
    Write-Host "DRY RUN: would submit $($prompts.Count) planning prompts per repetition."
    Write-Host "DRY RUN: no prompts would be executed as tools."
    exit 0
}

if (-not (Test-Path -LiteralPath $python)) { throw "Python benchmark environment not found: $python" }
if (-not (Test-Path -LiteralPath $settingsPath)) { throw "Settings not found: $settingsPath" }

$settings = Get-Content -LiteralPath $settingsPath -Raw -Encoding UTF8 | ConvertFrom-Json
$model = [string]$settings.model
$ollamaHost = [string]$settings.ollama_host
if ($ollamaHost -ne "http://127.0.0.1:11434") { throw "Ollama host must be http://127.0.0.1:11434." }

$tags = Invoke-RestMethod -Uri "$ollamaHost/api/tags" -TimeoutSec 10
$modelNames = @($tags.models | ForEach-Object { [string]$_.name })
if ($modelNames -notcontains $model) { throw "Configured model '$model' is not installed." }

New-Item -ItemType Directory -Force -Path $outRoot | Out-Null
$rawPath = Join-Path $outRoot "raw.jsonl"
$summaryCsv = Join-Path $outRoot "summary.csv"
$summaryMd = Join-Path $outRoot "summary.md"
$metadataPath = Join-Path $outRoot "metadata.json"
$sessionDb = Join-Path $outRoot "session_memory.db"

if (Test-Path -LiteralPath $rawPath) { Remove-Item -LiteralPath $rawPath -Force }

$port = Get-FreeLoopbackPort
$rng = [Security.Cryptography.RandomNumberGenerator]::Create()
$tokenBytes = New-Object byte[] 32
$rng.GetBytes($tokenBytes)
$rng.Dispose()
$token = (($tokenBytes | ForEach-Object { $_.ToString("x2") }) -join "")
$serverStartInfo = [Diagnostics.ProcessStartInfo]::new()
$serverStartInfo.FileName = $python
$serverStartInfo.Arguments = "-m uvicorn jarvis_ai.api.main:app --host 127.0.0.1 --port $port --no-access-log"
$serverStartInfo.WorkingDirectory = Join-Path $repoRoot "ai-server"
$serverStartInfo.UseShellExecute = $false
$serverStartInfo.CreateNoWindow = $true
$serverStartInfo.RedirectStandardOutput = $true
$serverStartInfo.RedirectStandardError = $true
$serverStartInfo.Environment["JARVIS_TOKEN"] = $token
$serverStartInfo.Environment["JARVIS_SESSION_DB_PATH"] = $sessionDb

$server = $null
$serverStartTime = $null
$records = @()

try {
    $server = [Diagnostics.Process]::Start($serverStartInfo)
    if ($null -eq $server) { throw "Failed to start the AI server." }
    $serverStartTime = $server.StartTime.ToUniversalTime()

    $healthUrl = "http://127.0.0.1:$port/health"
    $deadline = [DateTime]::UtcNow.AddSeconds(30)
    do {
        Start-Sleep -Milliseconds 250
        try {
            $health = Invoke-RestMethod -Uri $healthUrl -TimeoutSec 2
        } catch {
            $health = $null
        }
    } while ($null -eq $health -and [DateTime]::UtcNow -lt $deadline)
    if ($null -eq $health -or $health.status -ne "ok") {
        throw "AI server did not become healthy within 30 seconds."
    }

    $commit = (& git -C $repoRoot rev-parse HEAD 2>$null | Out-String).Trim()
    $dotnetVersion = (& dotnet --version 2>$null | Out-String).Trim()
    $pythonVersion = (& $python --version 2>&1 | Out-String).Trim()
    $ollamaVersion = (& ollama --version 2>&1 | Out-String).Trim()
    $initialOllamaModels = @(Get-OllamaPs)
    $initialModel = @($initialOllamaModels | Where-Object { [string]$_.name -eq $model })
    $modelState = if ($initialModel.Count -gt 0) { "warm" } else { "cold_or_unloaded" }

    $metadata = [ordered]@{
        schema_version = 1
        benchmark = "jarvis-single-agent-v1"
        started_at = [DateTimeOffset]::UtcNow.ToString("O")
        commit = $commit
        model = $model
        model_state_before = $modelState
        repetitions = $Reps
        prompt_count = $prompts.Count
        os = ([Runtime.InteropServices.RuntimeInformation]::OSDescription)
        dotnet_version = $dotnetVersion
        python_version = $pythonVersion
        ollama_version = $ollamaVersion
        ai_server_port = $port
        session_database = $sessionDb
        initial_ollama_models = @($initialOllamaModels)
        no_prompts_executed_as_tools = $true
    }
    $metadata | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $metadataPath -Encoding UTF8

    for ($rep = 1; $rep -le $Reps; $rep++) {
        foreach ($promptItem in $prompts) {
            $sessionId = "benchmark-r$rep-" + [string]$promptItem.id
            $bodyObject = [ordered]@{
                schema_version = 1
                session_id = $sessionId
                text = [string]$promptItem.prompt
                locale = "en-US"
            }
            $body = $bodyObject | ConvertTo-Json -Depth 5 -Compress
            $before = Get-MemorySnapshot
            $stopwatch = [Diagnostics.Stopwatch]::StartNew()
            $task = [Management.Automation.PowerShell]::Create()
            [void]$task.AddScript({
                param($Url, $Token, $Body)
                Invoke-RestMethod -Uri $Url -Method Post -Headers @{ "X-Jarvis-Token" = $Token } -ContentType "application/json" -Body $Body -TimeoutSec 390
            }).AddArgument("http://127.0.0.1:$port/v1/plan").AddArgument($token).AddArgument($body)
            $async = $task.BeginInvoke()
            $samples = @()
            $errorText = ""
            $response = $null
            while (-not $async.IsCompleted) {
                $samples += Get-MemorySnapshot
                Start-Sleep -Milliseconds 250
            }
            $stopwatch.Stop()
            try {
                $response = $task.EndInvoke($async)
            } catch {
                $errorText = $_.Exception.Message
            }
            $after = Get-MemorySnapshot
            $task.Dispose()

            $status = if ($null -ne $response) { [string]$response.status } else { "exception" }
            $intentSource = if ($null -ne $response -and $null -ne $response.intent) { [string]$response.intent.source } else { "" }
            $toolIds = @()
            if ($null -ne $response -and $null -ne $response.steps) {
                $toolIds = @($response.steps | ForEach-Object { [string]$_.tool_call.tool_id })
            }
            $passed = $false
            if ([string]$promptItem.expected_status -eq "reject") {
                $passed = $status -in @("clarify","unsupported","error")
            } else {
                $passed = $status -eq "ok" -and $toolIds -contains [string]$promptItem.tool
            }

            $peakWorking = 0.0
            $peakPrivate = 0.0
            foreach ($sample in $samples) {
                foreach ($process in $sample.processes) {
                    $peakWorking = [Math]::Max($peakWorking, [double]$process.working_set_mb)
                    $peakPrivate = [Math]::Max($peakPrivate, [double]$process.private_mb)
                }
            }

            $record = [ordered]@{
                row_type = "benchmark"
                repetition = $rep
                case_id = [string]$promptItem.id
                expected_status = [string]$promptItem.expected_status
                expected_tool = [string]$promptItem.tool
                model = $model
                model_state_before = $modelState
                status = $status
                intent_source = $intentSource
                tool_ids = $toolIds
                passed = $passed
                latency_ms = [Math]::Round($stopwatch.Elapsed.TotalMilliseconds, 2)
                error = $errorText
                peak_working_set_mb = [Math]::Round($peakWorking, 2)
                peak_private_mb = [Math]::Round($peakPrivate, 2)
                before = $before
                after = $after
                samples = $samples
                response = if ($null -ne $response) { $response } else { $null }
            }
            ($record | ConvertTo-Json -Depth 12 -Compress) | Add-Content -LiteralPath $rawPath -Encoding UTF8
            $records += [pscustomobject]$record
            $toolText = if ($toolIds.Count -gt 0) { $toolIds -join "," } else { "-" }
            Write-Host ("r{0} {1}: {2} ms, {3}, {4}, source={5}, pass={6}" -f $rep, $promptItem.id, $record.latency_ms, $status, $toolText, $intentSource, $passed)
        }
    }

    $csv = New-Object System.Collections.Generic.List[object]
    foreach ($group in ($records | Group-Object -Property case_id)) {
        $latencies = @($group.Group | ForEach-Object { [double]$_.latency_ms })
        $passCount = @($group.Group | Where-Object { $_.passed }).Count
        $statusCounts = $group.Group | Group-Object -Property status
        $statusText = ($statusCounts | ForEach-Object { "$($_.Name)= $($_.Count)" }) -join "; "
        $csv.Add([pscustomobject][ordered]@{
            case_id = $group.Name
            reps = $group.Count
            passed = $passCount
            pass_rate = [Math]::Round($passCount / $group.Count, 4)
            mean_ms = [Math]::Round((($latencies | Measure-Object -Average).Average), 2)
            median_ms = Get-Median -Values ([double[]]$latencies)
            p95_ms = Get-P95 -Values ([double[]]$latencies)
            statuses = $statusText
            peak_working_set_mb = [Math]::Round((($group.Group | Measure-Object -Property peak_working_set_mb -Maximum).Maximum), 2)
            peak_private_mb = [Math]::Round((($group.Group | Measure-Object -Property peak_private_mb -Maximum).Maximum), 2)
        })
    }
    $csv | Export-Csv -LiteralPath $summaryCsv -NoTypeInformation -Encoding UTF8

    $total = $records.Count
    $passed = @($records | Where-Object { $_.passed }).Count
    $statuses = $records | Group-Object -Property status
    $statusSummary = ($statuses | ForEach-Object { "- $($_.Name): $($_.Count)" }) -join "`n"
    $allLatencies = @($records | ForEach-Object { [double]$_.latency_ms })
    $lines = @(
        "# Single-agent benchmark summary",
        "",
        "Prompts per repetition: $($prompts.Count)",
        "Repetitions: $Reps",
        "Total calls: $total",
        "Passed: $passed",
        "Pass rate: $([Math]::Round($passed / $total, 4))",
        "Mean latency: $([Math]::Round((($allLatencies | Measure-Object -Average).Average), 2)) ms",
        "Median latency: $(Get-Median -Values ([double[]]$allLatencies)) ms",
        "P95 latency: $(Get-P95 -Values ([double[]]$allLatencies)) ms",
        "",
        "## Status counts",
        "",
        $statusSummary,
        "",
        "## Interpretation",
        "",
        "- This benchmark measures `/v1/plan` planning latency and in-process memory samples.",
        "- No benchmark prompt is executed as a tool.",
        "- Approval, tool execution, independent verification, reporting, and UI latency are not included.",
        "- Session text is written only to the benchmark output directory.",
        "- A warm/colder model state is derived from `/api/ps` before the benchmark.",
        "",
        "## Per-case results",
        "",
        "| Case | Reps | Pass rate | Mean ms | Median ms | P95 ms | Statuses | Peak working-set MB | Peak private MB |",
        "|---|---:|---:|---:|---:|---:|---|---:|---:|"
    )
    foreach ($row in $csv) {
        $lines += "| $($row.case_id) | $($row.reps) | $($row.pass_rate) | $($row.mean_ms) | $($row.median_ms) | $($row.p95_ms) | $($row.statuses) | $($row.peak_working_set_mb) | $($row.peak_private_mb) |"
    }
    $lines | Set-Content -LiteralPath $summaryMd -Encoding UTF8

    Write-Host ""
    Write-Host "Benchmark complete."
    Write-Host "Output: $outRoot"
    Write-Host "Raw rows: $rawPath"
    Write-Host "Summary: $summaryMd"
} finally {
    if ($null -ne $server) {
        try {
            if (-not $server.HasExited) {
                $server.Kill()
                [void]$server.WaitForExit(5000)
            }
        } finally {
            $server.Dispose()
        }
    }
}
