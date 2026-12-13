using System.Text.Json;
using Jarvis.Contracts;
using Jarvis.Safety;

namespace Jarvis.Tools;

public sealed class SetupUserPathExecutor : IToolExecutor
{
    private readonly AuthorizationService _authorizationService;
    private readonly SetupPackageCatalog _catalog;
    private readonly IUserPathStore _pathStore;
    private readonly ISetupPackageLocationProvider _locationProvider;
    private readonly IClock _clock;

    public SetupUserPathExecutor(
        AuthorizationService authorizationService,
        SetupPackageCatalog catalog,
        IUserPathStore pathStore,
        ISetupPackageLocationProvider? locationProvider = null,
        IClock? clock = null)
    {
        _authorizationService = authorizationService ?? throw new ArgumentNullException(nameof(authorizationService));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _pathStore = pathStore ?? throw new ArgumentNullException(nameof(pathStore));
        _locationProvider = locationProvider ?? new CurrentUserSetupPackageLocationProvider();
        _clock = clock ?? SystemClock.Instance;
    }

    public string ToolId => "setup.add_user_path";

    public Task<ExecutionReceiptDto> ExecuteAsync(
        VerifiedAuthorization authorization,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(authorization);
        cancellationToken.ThrowIfCancellationRequested();
        var startedAt = _clock.UtcNow.ToString("O");
        _authorizationService.Consume(authorization, authorization.StepId);
        var packageId = ReadString(authorization.CanonicalArgs, "package_id");
        var signedPath = ReadString(authorization.CanonicalArgs, "path");
        if (!_catalog.TryResolve(packageId, out var package) || package is null || !package.AddsUserPath)
            return Task.FromResult(Failure(authorization, startedAt, "The package is not approved for a user PATH change."));

        var binPath = Path.Combine(_locationProvider.GetInstallPath(package.PackageId), "bin");
        var expectedArgument = $"%LOCALAPPDATA%\\Jarvis\\Tools\\{package.PackageId}\\bin";
        if (!string.Equals(signedPath, expectedArgument, StringComparison.Ordinal))
            return Task.FromResult(Failure(authorization, startedAt, "The signed PATH entry is not the catalog package bin directory."));

        var current = _pathStore.ReadUserPath() ?? string.Empty;
        var entries = current.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (!entries.Any(entry => IsSamePath(entry, binPath)))
        {
            var updated = string.IsNullOrWhiteSpace(current)
                ? binPath
                : current.TrimEnd(Path.PathSeparator) + Path.PathSeparator + binPath;
            _pathStore.WriteUserPath(updated);
        }
        return Task.FromResult(Success(authorization, startedAt, $"Added package '{package.PackageId}' bin directory to the current user's PATH."));
    }

    private static bool IsSamePath(string candidate, string expected)
    {
        var expanded = Environment.ExpandEnvironmentVariables(candidate);
        return string.Equals(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(expanded)),
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(expected)),
            StringComparison.OrdinalIgnoreCase);
    }

    private static string ReadString(IReadOnlyDictionary<string, object?> args, string name)
    {
        if (!args.TryGetValue(name, out var value) || value is null)
            return string.Empty;
        if (value is JsonElement element && element.ValueKind == JsonValueKind.String)
            return element.GetString() ?? string.Empty;
        return value as string ?? string.Empty;
    }

    private ExecutionReceiptDto Success(VerifiedAuthorization authorization, string startedAt, string message) =>
        new(1, authorization.StepId, authorization.AuthId, startedAt, _clock.UtcNow.ToString("O"), 0, true, message, string.Empty);

    private ExecutionReceiptDto Failure(VerifiedAuthorization authorization, string startedAt, string error) =>
        new(1, authorization.StepId, authorization.AuthId, startedAt, _clock.UtcNow.ToString("O"), 1, false, string.Empty, error);
}

public sealed class SetupVerifyInstallExecutor : IToolExecutor
{
    private readonly AuthorizationService _authorizationService;
    private readonly SetupPackageCatalog _catalog;
    private readonly ISetupPackageLocationProvider _locationProvider;
    private readonly IClock _clock;

    public SetupVerifyInstallExecutor(
        AuthorizationService authorizationService,
        SetupPackageCatalog catalog,
        ISetupPackageLocationProvider? locationProvider = null,
        IClock? clock = null)
    {
        _authorizationService = authorizationService ?? throw new ArgumentNullException(nameof(authorizationService));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _locationProvider = locationProvider ?? new CurrentUserSetupPackageLocationProvider();
        _clock = clock ?? SystemClock.Instance;
    }

    public string ToolId => "setup.verify_install";

    public Task<ExecutionReceiptDto> ExecuteAsync(
        VerifiedAuthorization authorization,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(authorization);
        cancellationToken.ThrowIfCancellationRequested();
        var startedAt = _clock.UtcNow.ToString("O");
        _authorizationService.Consume(authorization, authorization.StepId);
        var packageId = ReadString(authorization.CanonicalArgs, "package_id");
        var signedInstallPath = ReadString(authorization.CanonicalArgs, "install_path");
        if (!_catalog.TryResolve(packageId, out var package) || package is null)
            return Task.FromResult(Failure(authorization, startedAt, "The package is not approved by the catalog."));

        var installPath = _locationProvider.GetInstallPath(package.PackageId);
        var expectedInstallPath = $"%LOCALAPPDATA%\\Jarvis\\Tools\\{package.PackageId}";
        if (!string.Equals(signedInstallPath, expectedInstallPath, StringComparison.Ordinal))
            return Task.FromResult(Failure(authorization, startedAt, "The signed install path is not the catalog package root."));
        if (!SetupPackageCatalog.IsWithinJarvisToolsRoot(installPath, _locationProvider.GetToolsRoot()))
            return Task.FromResult(Failure(authorization, startedAt, "The package install root is outside the Jarvis Tools root."));
        if (!Directory.Exists(installPath))
            return Task.FromResult(Failure(authorization, startedAt, "The package install root does not exist."));

        foreach (var launcher in package.InstallLaunchers)
        {
            var launcherPath = Path.Combine(installPath, launcher.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(launcherPath))
                return Task.FromResult(Failure(authorization, startedAt, $"Catalog launcher '{launcher}' is absent."));
        }

        return Task.FromResult(new ExecutionReceiptDto(
            1,
            authorization.StepId,
            authorization.AuthId,
            startedAt,
            _clock.UtcNow.ToString("O"),
            0,
            true,
            "Catalog package installation exists and its launcher files are present.",
            string.Empty));
    }

    private static string ReadString(IReadOnlyDictionary<string, object?> args, string name)
    {
        if (!args.TryGetValue(name, out var value) || value is null)
            return string.Empty;
        if (value is JsonElement element && element.ValueKind == JsonValueKind.String)
            return element.GetString() ?? string.Empty;
        return value as string ?? string.Empty;
    }

    private ExecutionReceiptDto Failure(VerifiedAuthorization authorization, string startedAt, string error) =>
        new(1, authorization.StepId, authorization.AuthId, startedAt, _clock.UtcNow.ToString("O"), 1, false, string.Empty, error);
}
