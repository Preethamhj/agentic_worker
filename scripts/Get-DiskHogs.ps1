<#
.SYNOPSIS
  Read-only report of what uses the most space on C:, split into Windows vs other,
  plus the top 10 largest files that are normally safe to delete.
.NOTES
  Never deletes anything. Run as Administrator for complete numbers (Windows, Recycle Bin).
  Usage: powershell -ExecutionPolicy Bypass -File scripts\Get-DiskHogs.ps1 [-Drive C:\] [-Top 10]
#>
param(
    [string]$Drive = 'C:\',
    [int]$Top = 10
)

Add-Type -Language CSharp -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

public class ScanResult {
    public string Root; public long Bytes; public int Files;
    public List<KeyValuePair<string,long>> Candidates = new List<KeyValuePair<string,long>>();
}

public static class DiskScan {
    static readonly string[] CandExt = { ".tmp", ".dmp", ".etl", ".iso", ".msi", ".cab", ".old", ".bak", ".chk", ".log", ".exe", ".zip", ".7z", ".rar" };
    static readonly string[] CandDirs = {
        @"\temp\", @"\windows\temp\", @"\softwaredistribution\download\", @"\crashdumps\", @"\windows\logs\",
        @"\werreportqueue\", @"\inetcache\", @"\cache\", @"\code cache\", @"\gpucache\", @"\windows.old\",
        @"\windows\minidump\", @"\windows\installer\$patchcache$\", @"\downloads\", @"\$recycle.bin\", @"\npm-cache\", @"\pip\cache\"
    };

    static bool IsCandidate(string path, string ext, long size) {
        if (size < 20L * 1024 * 1024) return false;
        string p = path.ToLowerInvariant();
        bool inDir = false;
        foreach (var d in CandDirs) if (p.Contains(d)) { inDir = true; break; }
        if (!inDir) {
            string name = Path.GetFileName(p);
            return name == "hiberfil.sys" ? false : (ext == ".dmp" || ext == ".etl" || ext == ".tmp");
        }
        // Inside Downloads only flag installers/archives/images, not documents.
        if (p.Contains(@"\downloads\")) {
            foreach (var e in CandExt) if (ext == e) return true;
            return false;
        }
        return true;
    }

    static void Walk(string root, ScanResult r) {
        var stack = new Stack<string>();
        stack.Push(root);
        while (stack.Count > 0) {
            string dir = stack.Pop();
            try {
                var di = new DirectoryInfo(dir);
                foreach (var f in di.EnumerateFiles()) {
                    try {
                        if ((f.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                        long len = f.Length;
                        r.Bytes += len; r.Files++;
                        if (IsCandidate(f.FullName, f.Extension.ToLowerInvariant(), len)) {
                            r.Candidates.Add(new KeyValuePair<string,long>(f.FullName, len));
                            if (r.Candidates.Count > 400) {
                                r.Candidates.Sort((a, b) => b.Value.CompareTo(a.Value));
                                r.Candidates.RemoveRange(100, r.Candidates.Count - 100);
                            }
                        }
                    } catch { }
                }
                foreach (var d in di.EnumerateDirectories()) {
                    if ((d.Attributes & FileAttributes.ReparsePoint) != 0) continue; // skip junctions/symlinks
                    stack.Push(d.FullName);
                }
            } catch { } // access denied / vanished
        }
    }

    public static ScanResult[] Run(string drive) {
        var entries = new List<string>(Directory.GetDirectories(drive));
        var rootFiles = new ScanResult { Root = "(files in drive root: pagefile/hiberfil/swapfile)" };
        foreach (var f in new DirectoryInfo(drive).EnumerateFiles()) {
            try { rootFiles.Bytes += f.Length; rootFiles.Files++; } catch { }
        }
        var results = new List<ScanResult>();
        var lk = new object();
        Parallel.ForEach(entries, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, e => {
            try {
                if ((new DirectoryInfo(e).Attributes & FileAttributes.ReparsePoint) != 0) return;
            } catch { return; }
            var r = new ScanResult { Root = e };
            Walk(e, r);
            lock (lk) results.Add(r);
        });
        results.Add(rootFiles);
        return results.ToArray();
    }
}
'@

function Format-Size([long]$b) {
    if ($b -ge 1GB) { '{0:N2} GB' -f ($b / 1GB) } elseif ($b -ge 1MB) { '{0:N1} MB' -f ($b / 1MB) } else { '{0:N0} KB' -f ($b / 1KB) }
}

$sw = [Diagnostics.Stopwatch]::StartNew()
Write-Host "Scanning $Drive (read-only, parallel)..." -ForegroundColor Cyan
$results = [DiskScan]::Run($Drive)

$windowsNames = @('Windows', '$Recycle.Bin', 'System Volume Information', 'Recovery', '$WinREAgent', 'Windows.old', '$WINDOWS.~BT', '$Windows.~WS')
$isWin = { param($r) ($windowsNames -contains (Split-Path $r.Root -Leaf)) -or $r.Root -like '*(files in drive root*' }

$win   = $results | Where-Object { & $isWin $_ }
$other = $results | Where-Object { -not (& $isWin $_) }

$winTotal   = ($win   | Measure-Object Bytes -Sum).Sum
$otherTotal = ($other | Measure-Object Bytes -Sum).Sum

Write-Host "`n=== Summary ===" -ForegroundColor Yellow
[pscustomobject]@{ Category = 'Windows / system'; Size = Format-Size $winTotal }   | Format-Table -AutoSize
[pscustomobject]@{ Category = 'Programs / user / other'; Size = Format-Size $otherTotal } | Format-Table -AutoSize

Write-Host '=== Windows-related (by folder) ===' -ForegroundColor Yellow
$win | Sort-Object Bytes -Descending |
    Select-Object @{n='Size';e={Format-Size $_.Bytes}}, Files, Root | Format-Table -AutoSize

Write-Host '=== Programs / user data / other (by top-level folder) ===' -ForegroundColor Yellow
$other | Sort-Object Bytes -Descending |
    Select-Object @{n='Size';e={Format-Size $_.Bytes}}, Files, Root | Format-Table -AutoSize

Write-Host "=== Top $Top files that are normally safe to delete (temp, caches, dumps, installers, Recycle Bin) ===" -ForegroundColor Yellow
$cands = $results | ForEach-Object { $_.Candidates } | Sort-Object Value -Descending | Select-Object -First $Top
if ($cands) {
    $cands | Select-Object @{n='Size';e={Format-Size $_.Value}}, @{n='Path';e={$_.Key}} | Format-Table -AutoSize -Wrap
    Write-Host 'Review each path before deleting. Nothing was deleted by this script.' -ForegroundColor Green
} else {
    Write-Host 'No large deletable candidates found (>= 20 MB).'
}

Write-Host ('Done in {0:N1}s. Run as Administrator for complete Windows/Recycle Bin numbers.' -f $sw.Elapsed.TotalSeconds) -ForegroundColor Cyan
