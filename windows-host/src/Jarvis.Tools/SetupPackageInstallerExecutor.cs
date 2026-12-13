using System.IO.Compression;
using System.Security.Cryptography;
using Jarvis.Contracts;
using Jarvis.Safety;

namespace Jarvis.Tools;

public interface ISetupArchiveSource
{
    Task DownloadAsync(Uri archiveUri, string destinationPath, CancellationToken cancellationToken);
}

public interface ISetupOfflineArchiveSource
{
    Task VerifyAndStageAsync(
        string archivePath,
        string expectedSha256,
        string stagingArchivePath,
        CancellationToken cancellationToken);
}

public sealed class LocalSetupOfflineArchiveSource : ISetupOfflineArchiveSource
{
    public async Task VerifyAndStageAsync(
        string archivePath,
        string expectedSha256,
        string stagingArchivePath,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(archivePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedSha256);
        ArgumentException.ThrowIfNullOrWhiteSpace(stagingArchivePath);
        cancellationToken.ThrowIfCancellationRequested();
        if (!File.Exists(archivePath))
            throw new FileNotFoundException("The user-supplied offline archive was not found.", archivePath);

        await using var source = new FileStream(archivePath, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024, true);
        await using var destination = new FileStream(stagingArchivePath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1024 * 1024, true);
        var buffer = new byte[1024 * 1024];
        using var sha = SHA256.Create();
        while (true)
        {
            var read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            if (read == 0)
                break;
            sha.TransformBlock(buffer, 0, read, null, 0);
            await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
        }
        sha.TransformFinalBlock([], 0, 0);
        await destination.FlushAsync(cancellationToken).ConfigureAwait(false);
        var actual = Convert.ToHexString(sha.Hash!).ToLowerInvariant();
        if (!string.Equals(actual, expectedSha256, StringComparison.OrdinalIgnoreCase))
            throw new CryptographicException("The offline archive SHA-256 does not match the catalog.");
    }
}

public interface ISetupPackageLocationProvider
{
    string GetToolsRoot();
    string GetInstallPath(string packageId);
}

public sealed class CurrentUserSetupPackageLocationProvider : ISetupPackageLocationProvider
{
    public string GetToolsRoot()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localAppData))
            throw new InvalidOperationException("The current user's Local AppData directory could not be resolved.");
        return Path.GetFullPath(Path.Combine(localAppData, "Jarvis", "Tools"));
    }

    public string GetInstallPath(string packageId) =>
        Path.GetFullPath(Path.Combine(GetToolsRoot(), packageId));
}

public sealed class CatalogSetupArchiveSource : ISetupArchiveSource
{
    private const long MaximumArchiveBytes = 8L * 1024 * 1024 * 1024;
    private readonly SetupPackageCatalog _catalog;
    private readonly HttpClient _client;

    public CatalogSetupArchiveSource(SetupPackageCatalog catalog, HttpClient? client = null)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _client = client ?? new HttpClient(new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false
        })
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
    }

    public async Task DownloadAsync(
        Uri archiveUri,
        string destinationPath,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(archiveUri);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        if (!archiveUri.IsAbsoluteUri
            || archiveUri.Scheme != Uri.UriSchemeHttps
            || archiveUri.Port != 443
            || !string.IsNullOrEmpty(archiveUri.UserInfo)
            || !string.IsNullOrEmpty(archiveUri.Query)
            || !string.IsNullOrEmpty(archiveUri.Fragment))
        {
            throw new InvalidOperationException("Package archive URL must be HTTPS on port 443.");
        }

        var matched = _catalog.Packages.Any(package =>
            package.ExecutionEnabled &&
            package.SourceType == "network" &&
            package.ArchiveUri is not null &&
            string.Equals(archiveUri.AbsoluteUri, package.ArchiveUri.AbsoluteUri, StringComparison.OrdinalIgnoreCase));
        if (!matched)
            throw new InvalidOperationException("Package archive URL is not approved by the catalog.");

        using var request = new HttpRequestMessage(HttpMethod.Get, archiveUri);
        using var response = await _client.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"Catalog archive server returned HTTP {(int)response.StatusCode}.");
        if (response.Content.Headers.ContentLength is > MaximumArchiveBytes)
            throw new InvalidDataException("Catalog archive exceeds the 8 GiB size limit.");

        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using var destination = new FileStream(
            destinationPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 1024 * 1024,
            useAsync: true);
        var buffer = new byte[1024 * 1024];
        long total = 0;
        while (true)
        {
            var read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            if (read == 0)
                break;
            total = checked(total + read);
            if (total > MaximumArchiveBytes)
                throw new InvalidDataException("Catalog archive exceeds the 8 GiB size limit.");
            await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
        }
        await destination.FlushAsync(cancellationToken).ConfigureAwait(false);
    }
}

public sealed class OfflineArchiveSetupPackageInstallerExecutor : IToolExecutor
{
    private readonly AuthorizationService _authorizationService;
    private readonly SetupPackageCatalog _catalog;
    private readonly ISetupOfflineArchiveSource _archiveSource;
    private readonly ISetupPackageLocationProvider _locationProvider;
    private readonly IClock _clock;

    public OfflineArchiveSetupPackageInstallerExecutor(
        AuthorizationService authorizationService,
        SetupPackageCatalog catalog,
        ISetupOfflineArchiveSource? archiveSource = null,
        ISetupPackageLocationProvider? locationProvider = null,
        IClock? clock = null)
    {
        _authorizationService = authorizationService ?? throw new ArgumentNullException(nameof(authorizationService));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _archiveSource = archiveSource ?? new LocalSetupOfflineArchiveSource();
        _locationProvider = locationProvider ?? new CurrentUserSetupPackageLocationProvider();
        _clock = clock ?? SystemClock.Instance;
    }

    public string ToolId => "setup.install_offline_archive";

    public async Task<ExecutionReceiptDto> ExecuteAsync(
        VerifiedAuthorization authorization,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(authorization);
        cancellationToken.ThrowIfCancellationRequested();
        var startedAt = _clock.UtcNow.ToString("O");
        _authorizationService.Consume(authorization, authorization.StepId);

        if (!authorization.CanonicalArgs.TryGetValue("package_id", out var packageIdValue)
            || packageIdValue is not string packageId
            || !_catalog.TryResolve(packageId, out var package)
            || package is null
            || package.SourceType != "offline"
            || !authorization.CanonicalArgs.TryGetValue("archive_path", out var archivePathValue)
            || archivePathValue is not string archivePath
            || !authorization.CanonicalArgs.TryGetValue("archive_sha256", out var shaValue)
            || shaValue is not string sha
            || !string.Equals(sha, package.ArchiveSha256, StringComparison.OrdinalIgnoreCase)
            || !authorization.CanonicalArgs.TryGetValue("install_path", out var installPathValue)
            || installPathValue is not string signedInstallPath
            || !string.Equals(signedInstallPath, $"%LOCALAPPDATA%\\Jarvis\\Tools\\{package.PackageId}", StringComparison.Ordinal))
        {
            return Failure(authorization, startedAt, "Signed offline archive arguments do not match the catalog entry.");
        }

        var installPath = _locationProvider.GetInstallPath(package.PackageId);
        var stagingPath = Path.Combine(_locationProvider.GetToolsRoot(), $".setup-{package.PackageId}-{Guid.NewGuid():N}");
        var stagedArchivePath = Path.Combine(_locationProvider.GetToolsRoot(), $"jarvis-{package.PackageId}-{Guid.NewGuid():N}.zip");
        try
        {
            if (Directory.Exists(installPath) || File.Exists(installPath))
                return Failure(authorization, startedAt, "The package already exists at the approved install destination.");
            if (!SetupPackageCatalog.IsWithinJarvisToolsRoot(installPath, _locationProvider.GetToolsRoot()))
                return Failure(authorization, startedAt, "The package install destination is outside the Jarvis Tools root.");

            Directory.CreateDirectory(_locationProvider.GetToolsRoot());
            await _archiveSource.VerifyAndStageAsync(archivePath, package.ArchiveSha256, stagedArchivePath, cancellationToken).ConfigureAwait(false);
            Directory.CreateDirectory(stagingPath);
            await ExtractArchiveAsync(stagedArchivePath, stagingPath, package.ArchiveRoot, cancellationToken).ConfigureAwait(false);

            var stagedPackage = string.Equals(package.ArchiveRoot, ".", StringComparison.Ordinal)
                ? stagingPath
                : Path.Combine(stagingPath, package.ArchiveRoot);
            if (!Directory.Exists(stagedPackage))
                return Failure(authorization, startedAt, "The approved archive root was not present in the offline archive.");
            foreach (var launcher in package.InstallLaunchers)
            {
                if (!File.Exists(Path.Combine(stagedPackage, launcher.Replace('/', Path.DirectorySeparatorChar))))
                    return Failure(authorization, startedAt, $"Catalog launcher '{launcher}' was absent from the offline archive.");
            }

            Directory.Move(stagedPackage, installPath);
            return new ExecutionReceiptDto(1, authorization.StepId, authorization.AuthId, startedAt,
                _clock.UtcNow.ToString("O"), 0, true,
                $"Installed catalog package '{package.PackageId}' from a verified offline archive.",
                string.Empty);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is IOException
            or UnauthorizedAccessException
            or InvalidDataException
            or CryptographicException
            or ArgumentException
            or NotSupportedException)
        {
            return Failure(authorization, startedAt, $"Offline package installation failed: {exception.Message}");
        }
        finally
        {
            if (File.Exists(stagedArchivePath))
                File.Delete(stagedArchivePath);
            if (Directory.Exists(stagingPath))
                Directory.Delete(stagingPath, recursive: true);
        }
    }

    private static Task ExtractArchiveAsync(string archivePath, string stagingPath, string archiveRoot, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var archive = ZipFile.OpenRead(archivePath);
        foreach (var entry in archive.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var entryPath = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
            if (entryPath.StartsWith(@"..\" , StringComparison.Ordinal)
                || entryPath.Contains(@"\..\" , StringComparison.Ordinal)
                || entryPath.EndsWith(@"\.." , StringComparison.Ordinal)
                || entryPath.Contains(':'))
            {
                throw new InvalidDataException("The offline archive contains an unsafe path.");
            }

            var target = Path.GetFullPath(Path.Combine(stagingPath, entryPath));
            if (!target.StartsWith(Path.TrimEndingDirectorySeparator(stagingPath) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The offline archive escaped the staging directory.");
            if (string.IsNullOrEmpty(entry.Name))
            {
                Directory.CreateDirectory(target);
                continue;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            entry.ExtractToFile(target, overwrite: false);
        }
        return Task.CompletedTask;
    }

    private static ExecutionReceiptDto Failure(VerifiedAuthorization authorization, string startedAt, string error) =>
        new(1, authorization.StepId, authorization.AuthId, startedAt, DateTimeOffset.UtcNow.ToString("O"),
            1, false, string.Empty, error);
}

public sealed class SetupPackageInstallerExecutor : IToolExecutor
{
    private readonly AuthorizationService _authorizationService;
    private readonly SetupPackageCatalog _catalog;
    private readonly ISetupArchiveSource _archiveSource;
    private readonly ISetupPackageLocationProvider _locationProvider;
    private readonly IClock _clock;

    public SetupPackageInstallerExecutor(
        AuthorizationService authorizationService,
        SetupPackageCatalog catalog,
        ISetupArchiveSource archiveSource,
        ISetupPackageLocationProvider? locationProvider = null,
        IClock? clock = null)
    {
        _authorizationService = authorizationService ?? throw new ArgumentNullException(nameof(authorizationService));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _archiveSource = archiveSource ?? throw new ArgumentNullException(nameof(archiveSource));
        _locationProvider = locationProvider ?? new CurrentUserSetupPackageLocationProvider();
        _clock = clock ?? SystemClock.Instance;
    }

    public string ToolId => "setup.install_archive";

    public async Task<ExecutionReceiptDto> ExecuteAsync(
        VerifiedAuthorization authorization,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(authorization);
        cancellationToken.ThrowIfCancellationRequested();
        var startedAt = _clock.UtcNow.ToString("O");
        _authorizationService.Consume(authorization, authorization.StepId);

        if (!TryReadArgs(authorization, out var package, out var installPath, out var error))
            return Failure(authorization, startedAt, error);
        if (!package.ExecutionEnabled)
            return Failure(authorization, startedAt, "The catalog package is planning-only and live execution is not network-approved.");
        if (!SetupPackageCatalog.IsWithinJarvisToolsRoot(
                installPath,
                _locationProvider.GetToolsRoot()))
        {
            return Failure(authorization, startedAt, "The package install destination is outside the Jarvis Tools root.");
        }
        if (!Directory.Exists(installPath) && Directory.Exists(Path.GetDirectoryName(installPath)))
        {
            EnsureNoReparsePoints(Path.GetDirectoryName(installPath)!);
        }

        var archivePath = Path.Combine(
            Path.GetTempPath(),
            $"jarvis-{package.PackageId}-{Guid.NewGuid():N}.zip");
        var stagingPath = Path.Combine(
            _locationProvider.GetToolsRoot(),
            $".setup-{package.PackageId}-{Guid.NewGuid():N}");

        try
        {
            if (Directory.Exists(installPath) || File.Exists(installPath))
                return Failure(authorization, startedAt, "The package already exists at the approved install destination.");

            Directory.CreateDirectory(Path.GetDirectoryName(installPath)!);
            if (package.ArchiveUri is null)
                return Failure(authorization, startedAt, "The catalog package is not network-approved.");
            await _archiveSource.DownloadAsync(package.ArchiveUri, archivePath, cancellationToken).ConfigureAwait(false);
            await VerifySha256Async(archivePath, package.ArchiveSha256, cancellationToken).ConfigureAwait(false);

            Directory.CreateDirectory(stagingPath);
            await ExtractArchiveAsync(archivePath, stagingPath, package.ArchiveRoot, cancellationToken).ConfigureAwait(false);

            var stagedPackage = string.Equals(package.ArchiveRoot, ".", StringComparison.Ordinal)
                ? stagingPath
                : Path.Combine(stagingPath, package.ArchiveRoot);
            if (!Directory.Exists(stagedPackage))
                return Failure(authorization, startedAt, "The approved archive root was not present in the downloaded archive.");

            foreach (var launcher in package.InstallLaunchers)
            {
                if (!File.Exists(Path.Combine(stagedPackage, launcher.Replace('/', Path.DirectorySeparatorChar))))
                    return Failure(authorization, startedAt, $"Catalog launcher '{launcher}' was absent from the archive.");
            }

            Directory.Move(stagedPackage, installPath);
            return Success(authorization, startedAt, $"Installed catalog package '{package.PackageId}' into the Jarvis Tools root.");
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
            return Failure(authorization, startedAt, $"Package installation failed: {exception.Message}");
        }
        finally
        {
            if (File.Exists(archivePath))
                File.Delete(archivePath);
            if (Directory.Exists(stagingPath))
                Directory.Delete(stagingPath, recursive: true);
        }
    }

    private bool TryReadArgs(
        VerifiedAuthorization authorization,
        out SetupPackageDefinition package,
        out string installPath,
        out string error)
    {
        package = null!;
        installPath = string.Empty;
        error = string.Empty;
        if (!ReadString(authorization.CanonicalArgs, "package_id", out var packageId)
            || !_catalog.TryResolve(packageId, out var resolved)
            || resolved is null)
        {
            error = "The signed package ID is not approved by the package catalog.";
            return false;
        }
        package = resolved;
        if (!ReadString(authorization.CanonicalArgs, "archive_url", out var archiveUrl)
            || package.SourceType != "network"
            || package.ArchiveUri is null
            || !string.Equals(archiveUrl, package.ArchiveUri.AbsoluteUri, StringComparison.OrdinalIgnoreCase)
            || !ReadString(authorization.CanonicalArgs, "archive_sha256", out var sha256)
            || !string.Equals(sha256, package.ArchiveSha256, StringComparison.OrdinalIgnoreCase)
            || !ReadString(authorization.CanonicalArgs, "install_path", out var signedInstallPath))
        {
            error = "Signed package archive arguments do not match the catalog entry.";
            return false;
        }

        var expectedInstallPath = _locationProvider.GetInstallPath(package.PackageId);
        installPath = signedInstallPath.Replace("%LOCALAPPDATA%", Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), StringComparison.OrdinalIgnoreCase);
        installPath = installPath.Replace("\\Jarvis\\Tools\\", $"\\Jarvis\\Tools\\", StringComparison.OrdinalIgnoreCase);
        if (!string.Equals(
                signedInstallPath,
                $"%LOCALAPPDATA%\\Jarvis\\Tools\\{package.PackageId}",
                StringComparison.Ordinal))
        {
            error = "Signed install path is not the catalog package root.";
            return false;
        }
        installPath = expectedInstallPath;
        return true;
    }

    private static bool ReadString(
        IReadOnlyDictionary<string, object?> args,
        string name,
        out string value)
    {
        value = string.Empty;
        if (!args.TryGetValue(name, out var raw))
            return false;
        value = raw is System.Text.Json.JsonElement element && element.ValueKind == System.Text.Json.JsonValueKind.String
            ? element.GetString() ?? string.Empty
            : raw as string ?? string.Empty;
        return !string.IsNullOrWhiteSpace(value);
    }

    private static async Task VerifySha256Async(
        string archivePath,
        string expectedHash,
        CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(archivePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        var actual = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false));
        if (!string.Equals(actual, expectedHash, StringComparison.OrdinalIgnoreCase))
            throw new CryptographicException("Downloaded package archive SHA-256 did not match the catalog.");
    }

    private static async Task ExtractArchiveAsync(
        string archivePath,
        string stagingPath,
        string archiveRoot,
        CancellationToken cancellationToken)
    {
        const long MaximumExpandedBytes = 8L * 1024 * 1024 * 1024;
        const int MaximumArchiveEntries = 200_000;
        await using var stream = new FileStream(archivePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        if (archive.Entries.Count > MaximumArchiveEntries)
            throw new InvalidDataException("Catalog archive contains too many entries.");
        long expandedBytes = 0;
        foreach (var entry in archive.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (((entry.ExternalAttributes >> 16) & 0xF000) == 0xA000)
                throw new InvalidDataException("Catalog archive contains a symbolic link.");
            expandedBytes = checked(expandedBytes + entry.Length);
            if (expandedBytes > MaximumExpandedBytes)
                throw new InvalidDataException("Catalog archive exceeds the 8 GiB expanded size limit.");
            var normalized = entry.FullName.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
            if (!string.Equals(archiveRoot, ".", StringComparison.Ordinal)
                && !normalized.StartsWith(archiveRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                && !string.Equals(normalized.TrimEnd(Path.DirectorySeparatorChar), archiveRoot, StringComparison.Ordinal))
            {
                continue;
            }
            var target = Path.GetFullPath(Path.Combine(stagingPath, normalized));
            var root = Path.TrimEndingDirectorySeparator(stagingPath) + Path.DirectorySeparatorChar;
            if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Archive entry escapes the staging root.");
            if (entry.FullName.EndsWith("/", StringComparison.Ordinal))
            {
                Directory.CreateDirectory(target);
                continue;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            await using var source = entry.Open();
            await using var destination = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            await source.CopyToAsync(destination, cancellationToken).ConfigureAwait(false);
        }
    }

    private static void EnsureNoReparsePoints(string path)
    {
        var current = Path.GetFullPath(path);
        while (!string.IsNullOrEmpty(current))
        {
            if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Package installation path contains a reparse point.");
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
