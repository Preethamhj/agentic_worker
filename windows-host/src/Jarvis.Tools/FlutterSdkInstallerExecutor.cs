using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Text.Json;
using Jarvis.Contracts;
using Jarvis.Safety;

namespace Jarvis.Tools;

/// <summary>Installs the hash-pinned official Flutter SDK for the current Windows user.</summary>
public sealed class FlutterSdkInstallerExecutor : IToolExecutor
{
    private const long MaximumExpandedBytes = 8L * 1024 * 1024 * 1024;
    private const int MaximumArchiveEntries = 200_000;
    private const string InstallPathArgument = "%LOCALAPPDATA%\\Jarvis\\Tools\\flutter";
    private static readonly Regex VersionPattern = new(@"\A\d+\.\d+\.\d+\z", RegexOptions.CultureInvariant);
    private static readonly Regex HashPattern = new(@"\A[0-9a-fA-F]{64}\z", RegexOptions.CultureInvariant);
    private readonly AuthorizationService _authorizationService;
    private readonly IFlutterArchiveSource _archiveSource;
    private readonly IFlutterSdkLocationProvider _locationProvider;
    private readonly IClock _clock;

    public FlutterSdkInstallerExecutor(
        AuthorizationService authorizationService,
        IFlutterArchiveSource archiveSource,
        IFlutterSdkLocationProvider? locationProvider = null,
        IClock? clock = null)
    {
        _authorizationService = authorizationService ?? throw new ArgumentNullException(nameof(authorizationService));
        _archiveSource = archiveSource ?? throw new ArgumentNullException(nameof(archiveSource));
        _locationProvider = locationProvider ?? new CurrentUserFlutterSdkLocationProvider();
        _clock = clock ?? SystemClock.Instance;
    }

    public string ToolId => "flutter.install_sdk";

    public async Task<ExecutionReceiptDto> ExecuteAsync(
        VerifiedAuthorization authorization,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(authorization);
        cancellationToken.ThrowIfCancellationRequested();
        var startedAt = _clock.UtcNow.ToString("O");
        _authorizationService.Consume(authorization, authorization.StepId);

        if (!OperatingSystem.IsWindows())
            return Failure(authorization, startedAt, "Flutter SDK installation is supported only on Windows.");

        if (!TryReadRelease(authorization, out var version, out var uri, out var sha256, out var installPath, out var error))
            return Failure(authorization, startedAt, error);

        var expectedPath = _locationProvider.GetInstallPath();
        if (!string.Equals(installPath, expectedPath, StringComparison.OrdinalIgnoreCase))
            return Failure(authorization, startedAt, "The authorized Flutter installation path is not the fixed current-user target.");

        var parentPath = Path.GetDirectoryName(installPath)!;
        var archivePath = Path.Combine(Path.GetTempPath(), $"jarvis-flutter-{Guid.NewGuid():N}.zip");
        var stagingPath = Path.Combine(parentPath, $".flutter-install-{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(parentPath);
            EnsureNoReparsePoints(parentPath);
            if (Directory.Exists(installPath) || File.Exists(installPath))
                return Failure(authorization, startedAt, "A Flutter SDK already exists at the approved install path; it was not overwritten.");

            await _archiveSource.DownloadAsync(uri, archivePath, cancellationToken).ConfigureAwait(false);
            await VerifyArchiveHashAsync(archivePath, sha256, cancellationToken).ConfigureAwait(false);
            Directory.CreateDirectory(stagingPath);
            await ExtractArchiveAsync(archivePath, stagingPath, cancellationToken).ConfigureAwait(false);

            var stagedSdk = Path.Combine(stagingPath, "flutter");
            var versionFile = Path.Combine(stagedSdk, "version");
            var launcher = Path.Combine(stagedSdk, "bin", "flutter.bat");
            if (!File.Exists(versionFile)
                || !File.Exists(launcher)
                || !string.Equals((await File.ReadAllTextAsync(versionFile, cancellationToken).ConfigureAwait(false)).Trim(), version, StringComparison.Ordinal))
            {
                return Failure(authorization, startedAt, "The verified archive does not contain the expected Flutter SDK version and launcher.");
            }

            EnsureNoReparsePoints(parentPath);
            if (Directory.Exists(installPath) || File.Exists(installPath))
                return Failure(authorization, startedAt, "The approved install path appeared during installation; the existing target was left unchanged.");
            Directory.Move(stagedSdk, installPath);
            return Success(authorization, startedAt, $"Installed Flutter SDK {version} for the current user.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is IOException
            or UnauthorizedAccessException
            or HttpRequestException
            or InvalidDataException
            or CryptographicException
            or ArgumentException
            or NotSupportedException)
        {
            return Failure(authorization, startedAt, $"Flutter SDK installation failed: {exception.Message}");
        }
        finally
        {
            if (File.Exists(archivePath))
                File.Delete(archivePath);
            if (Directory.Exists(stagingPath))
                Directory.Delete(stagingPath, recursive: true);
        }
    }

    private bool TryReadRelease(
        VerifiedAuthorization authorization,
        out string version,
        out Uri uri,
        out string sha256,
        out string installPath,
        out string error)
    {
        version = ReadString(authorization.CanonicalArgs, "version");
        var archiveUrl = ReadString(authorization.CanonicalArgs, "archive_url");
        sha256 = ReadString(authorization.CanonicalArgs, "sha256");
        installPath = _locationProvider.GetInstallPath();
        error = string.Empty;
        uri = new Uri("https://invalid.invalid");

        if (!string.Equals(
            ReadString(authorization.CanonicalArgs, "install_path"),
            InstallPathArgument,
            StringComparison.Ordinal))
        {
            error = "Signed Flutter installation path is not the fixed current-user target.";
            return false;
        }

        if (!VersionPattern.IsMatch(version)
            || !HashPattern.IsMatch(sha256))
        {
            error = "Signed Flutter release arguments are invalid.";
            return false;
        }

        if (!Uri.TryCreate(archiveUrl, UriKind.Absolute, out var parsedUri)
            || !string.Equals(
                parsedUri.AbsolutePath,
                $"/flutter_infra_release/releases/stable/windows/flutter_windows_{version}-stable.zip",
                StringComparison.Ordinal))
        {
            error = "Signed Flutter archive URL does not match the pinned stable version.";
            return false;
        }

        uri = parsedUri;
        return true;
    }

    private static string ReadString(IReadOnlyDictionary<string, object?> args, string name)
    {
        if (!args.TryGetValue(name, out var value) || value is null)
            return string.Empty;
        return value is JsonElement element && element.ValueKind == JsonValueKind.String
            ? element.GetString() ?? string.Empty
            : value as string ?? string.Empty;
    }

    private static async Task VerifyArchiveHashAsync(
        string archivePath,
        string expectedHash,
        CancellationToken cancellationToken)
    {
        await using var archive = new FileStream(
            archivePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 1024 * 1024,
            useAsync: true);
        var actualHash = Convert.ToHexString(await SHA256.HashDataAsync(archive, cancellationToken).ConfigureAwait(false));
        if (!string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase))
            throw new CryptographicException("Downloaded Flutter archive SHA-256 does not match the approved release hash.");
    }

    private static async Task ExtractArchiveAsync(
        string archivePath,
        string stagingPath,
        CancellationToken cancellationToken)
    {
        await using var archiveStream = new FileStream(
            archivePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 1024 * 1024,
            useAsync: true);
        using var archive = new ZipArchive(archiveStream, ZipArchiveMode.Read, leaveOpen: false);
        if (archive.Entries.Count > MaximumArchiveEntries)
            throw new InvalidDataException("Flutter archive contains too many entries.");

        long expandedBytes = 0;
        foreach (var entry in archive.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var entryPath = GetSafeEntryPath(stagingPath, entry.FullName);
            expandedBytes = checked(expandedBytes + entry.Length);
            if (expandedBytes > MaximumExpandedBytes)
                throw new InvalidDataException("Flutter archive exceeds the 8 GiB extraction limit.");
            if (((entry.ExternalAttributes >> 16) & 0xF000) == 0xA000)
                throw new InvalidDataException("Flutter archive contains an unexpected symbolic link.");

            if (entry.FullName.EndsWith("/", StringComparison.Ordinal))
            {
                Directory.CreateDirectory(entryPath);
                continue;
            }

            var parent = Path.GetDirectoryName(entryPath)
                ?? throw new InvalidDataException("Flutter archive contains an invalid entry path.");
            Directory.CreateDirectory(parent);
            await using var source = entry.Open();
            await using var destination = new FileStream(
                entryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 81920,
                useAsync: true);
            var copied = await CopyEntryAsync(source, destination, entry.Length, cancellationToken).ConfigureAwait(false);
            if (copied != entry.Length)
                throw new InvalidDataException("Flutter archive entry length did not match its directory metadata.");
        }
    }

    private static string GetSafeEntryPath(string stagingPath, string archiveEntry)
    {
        if (string.IsNullOrWhiteSpace(archiveEntry)
            || archiveEntry.Contains('\\')
            || archiveEntry.Contains(':')
            || archiveEntry.Contains('\0')
            || archiveEntry.StartsWith("/", StringComparison.Ordinal)
            || !archiveEntry.StartsWith("flutter/", StringComparison.Ordinal)
            || archiveEntry.Split('/').Any(part => part is "." or ".."))
        {
            throw new InvalidDataException("Flutter archive contains an unsafe entry path.");
        }

        var fullStagingPath = Path.GetFullPath(stagingPath);
        var outputPath = Path.GetFullPath(Path.Combine(fullStagingPath, archiveEntry.Replace('/', Path.DirectorySeparatorChar)));
        var rootPrefix = Path.TrimEndingDirectorySeparator(fullStagingPath) + Path.DirectorySeparatorChar;
        if (!outputPath.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Flutter archive entry escapes its extraction directory.");
        return outputPath;
    }

    private static async Task<long> CopyEntryAsync(
        Stream source,
        Stream destination,
        long expectedLength,
        CancellationToken cancellationToken)
    {
        var buffer = new byte[81920];
        long total = 0;
        while (true)
        {
            var read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            if (read == 0)
                return total;
            total = checked(total + read);
            if (total > expectedLength)
                throw new InvalidDataException("Flutter archive entry expanded beyond its declared length.");
            await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
        }
    }

    private static void EnsureNoReparsePoints(string path)
    {
        var current = Path.GetFullPath(path);
        while (!string.IsNullOrEmpty(current))
        {
            if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Flutter installation path contains a reparse point.");
            var parent = Directory.GetParent(current)?.FullName;
            if (parent is null || string.Equals(parent, current, StringComparison.OrdinalIgnoreCase))
                break;
            current = parent;
        }
    }

    private ExecutionReceiptDto Success(VerifiedAuthorization authorization, string startedAt, string message) =>
        new(1, authorization.StepId, authorization.AuthId, startedAt, _clock.UtcNow.ToString("O"), 0, true, message, string.Empty);

    private ExecutionReceiptDto Failure(VerifiedAuthorization authorization, string startedAt, string error) =>
        new(1, authorization.StepId, authorization.AuthId, startedAt, _clock.UtcNow.ToString("O"), 1, false, string.Empty, error);
}
