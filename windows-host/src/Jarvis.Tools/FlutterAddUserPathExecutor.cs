using System.Text.Json;
using Jarvis.Contracts;
using Jarvis.Safety;

namespace Jarvis.Tools;

/// <summary>Adds only the fixed Flutter SDK bin directory to the current user's PATH.</summary>
public sealed class FlutterAddUserPathExecutor : IToolExecutor
{
    private const string ApprovedPath = "%LOCALAPPDATA%\\Jarvis\\Tools\\flutter\\bin";
    private readonly AuthorizationService _authorizationService;
    private readonly IUserPathStore _pathStore;
    private readonly IFlutterSdkLocationProvider _locationProvider;
    private readonly IClock _clock;

    public FlutterAddUserPathExecutor(
        AuthorizationService authorizationService,
        IUserPathStore pathStore,
        IFlutterSdkLocationProvider? locationProvider = null,
        IClock? clock = null)
    {
        _authorizationService = authorizationService ?? throw new ArgumentNullException(nameof(authorizationService));
        _pathStore = pathStore ?? throw new ArgumentNullException(nameof(pathStore));
        _locationProvider = locationProvider ?? new CurrentUserFlutterSdkLocationProvider();
        _clock = clock ?? SystemClock.Instance;
    }

    public string ToolId => "flutter.add_user_path";

    public Task<ExecutionReceiptDto> ExecuteAsync(
        VerifiedAuthorization authorization,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(authorization);
        cancellationToken.ThrowIfCancellationRequested();
        var startedAt = _clock.UtcNow.ToString("O");
        _authorizationService.Consume(authorization, authorization.StepId);

        if (!OperatingSystem.IsWindows())
            return Task.FromResult(Failure(authorization, startedAt, "User PATH updates are supported only on Windows."));

        var authorizedPath = ReadPath(authorization.CanonicalArgs);
        if (!string.Equals(authorizedPath, ApprovedPath, StringComparison.Ordinal))
            return Task.FromResult(Failure(authorization, startedAt, "Signed PATH argument is not the fixed Flutter SDK bin directory."));

        var installPath = _locationProvider.GetInstallPath();
        var expectedPath = Path.GetFullPath(Path.Combine(installPath, "bin"));
        if (!File.Exists(Path.Combine(expectedPath, "flutter.bat")))
            return Task.FromResult(Failure(authorization, startedAt, "Flutter is not installed at the approved user location; PATH was not changed."));

        var currentPath = _pathStore.ReadUserPath() ?? string.Empty;
        var entries = currentPath.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (!entries.Any(entry => IsSamePath(entry, expectedPath)))
        {
            var updatedPath = string.IsNullOrEmpty(currentPath)
                ? expectedPath
                : currentPath.TrimEnd(Path.PathSeparator) + Path.PathSeparator + expectedPath;
            try
            {
                _pathStore.WriteUserPath(updatedPath);
            }
            catch (Exception exception) when (
                exception is ArgumentException
                or IOException
                or UnauthorizedAccessException
                or PlatformNotSupportedException
                or System.Security.SecurityException)
            {
                return Task.FromResult(Failure(authorization, startedAt, $"Could not update the current user's PATH: {exception.Message}"));
            }
        }

        return Task.FromResult(new ExecutionReceiptDto(
            1,
            authorization.StepId,
            authorization.AuthId,
            startedAt,
            _clock.UtcNow.ToString("O"),
            0,
            true,
            $"Added the Flutter bin directory to the current user's PATH: {expectedPath}",
            string.Empty));
    }

    private static string ReadPath(IReadOnlyDictionary<string, object?> args)
    {
        if (!args.TryGetValue("path", out var value) || value is null)
            return string.Empty;
        return value is JsonElement element && element.ValueKind == JsonValueKind.String
            ? element.GetString() ?? string.Empty
            : value as string ?? string.Empty;
    }

    private static bool IsSamePath(string candidate, string expectedPath)
    {
        try
        {
            var expanded = Environment.ExpandEnvironmentVariables(candidate);
            return string.Equals(
                Path.TrimEndingDirectorySeparator(Path.GetFullPath(expanded)),
                Path.TrimEndingDirectorySeparator(expectedPath),
                StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception exception) when (
            exception is ArgumentException
            or IOException
            or NotSupportedException)
        {
            return false;
        }
    }

    private ExecutionReceiptDto Failure(VerifiedAuthorization authorization, string startedAt, string error) =>
        new(1, authorization.StepId, authorization.AuthId, startedAt, _clock.UtcNow.ToString("O"), 1, false, string.Empty, error);
}
