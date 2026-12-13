using System.Text.Json;
using Jarvis.Contracts;
using Jarvis.Safety;

namespace Jarvis.Tools;

/// <summary>Returns a successful receipt only after validating canonical static-build arguments.</summary>
public sealed class StaticBuildVerifyExecutor : IToolExecutor
{
    private readonly AuthorizationService _authorizationService;
    private readonly IStaticBuildLocationProvider _locationProvider;
    private readonly IClock _clock;

    public StaticBuildVerifyExecutor(
        AuthorizationService authorizationService,
        IStaticBuildLocationProvider? locationProvider = null,
        IClock? clock = null)
    {
        _authorizationService = authorizationService ?? throw new ArgumentNullException(nameof(authorizationService));
        _locationProvider = locationProvider ?? new CurrentUserStaticBuildLocationProvider();
        _clock = clock ?? SystemClock.Instance;
    }

    public string ToolId => "build.verify_static";

    public Task<ExecutionReceiptDto> ExecuteAsync(
        VerifiedAuthorization authorization,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(authorization);
        cancellationToken.ThrowIfCancellationRequested();
        var startedAt = _clock.UtcNow.ToString("O");
        _authorizationService.Consume(authorization, authorization.StepId);

        if (!ReadString(authorization.CanonicalArgs, "project_id", out var projectId)
            || !StaticBuildCatalog.IsSafeProjectId(projectId)
            || !ReadString(authorization.CanonicalArgs, "entry_file", out var entryFile)
            || !StaticBuildCatalog.IsSafeRelativePath(entryFile))
        {
            return Task.FromResult(Failure(authorization, startedAt, "The static build verification arguments are invalid."));
        }
        var projectPath = _locationProvider.GetProjectPath(projectId);
        var entryPath = Path.GetFullPath(Path.Combine(projectPath, entryFile.Replace('/', Path.DirectorySeparatorChar)));
        if (!File.Exists(entryPath))
            return Task.FromResult(Failure(authorization, startedAt, "The static build entry file does not exist."));
        return Task.FromResult(new ExecutionReceiptDto(
            1, authorization.StepId, authorization.AuthId, startedAt, _clock.UtcNow.ToString("O"),
            0, true, "The static website entry file exists in the isolated build workspace.", string.Empty));
    }

    private static bool ReadString(IReadOnlyDictionary<string, object?> args, string name, out string value)
    {
        if (args.TryGetValue(name, out var raw) && raw is not null)
        {
            if (raw is JsonElement element && element.ValueKind == JsonValueKind.String)
            {
                value = element.GetString() ?? string.Empty;
                return true;
            }
            if (raw is string text)
            {
                value = text;
                return true;
            }
        }
        value = string.Empty;
        return false;
    }

    private ExecutionReceiptDto Failure(VerifiedAuthorization authorization, string startedAt, string error) =>
        new(1, authorization.StepId, authorization.AuthId, startedAt, _clock.UtcNow.ToString("O"),
            1, false, string.Empty, error);
}
