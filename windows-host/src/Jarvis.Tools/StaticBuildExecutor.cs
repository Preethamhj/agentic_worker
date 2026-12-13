using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Jarvis.Contracts;
using Jarvis.Safety;

namespace Jarvis.Tools;

/// <summary>Defines an isolated static website project workspace.</summary>
public sealed class StaticBuildCatalog
{
    public static bool IsSafeRelativePath(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || relativePath.Length > 120)
            return false;
        var normalized = relativePath.Replace('\\', '/');
        if (normalized.StartsWith('/') || normalized.Contains(':'))
            return false;
        return !normalized.Split('/').Any(part => part is "" or "." or "..");
    }

    public static bool IsSafeProjectId(string projectId) =>
        !string.IsNullOrEmpty(projectId)
        && projectId.Length >= 1
        && projectId.Length <= 64
        && ((projectId[0] >= 'a' && projectId[0] <= 'z') || (projectId[0] >= '0' && projectId[0] <= '9'))
        && ((projectId[^1] >= 'a' && projectId[^1] <= 'z') || (projectId[^1] >= '0' && projectId[^1] <= '9'))
        && projectId.All(character =>
            (character >= 'a' && character <= 'z')
            || (character >= '0' && character <= '9')
            || character == '-');
}

public interface IStaticBuildLocationProvider
{
    string GetBuildsRoot();
    string GetProjectPath(string projectId);
}

public sealed class CurrentUserStaticBuildLocationProvider : IStaticBuildLocationProvider
{
    public string GetBuildsRoot()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localAppData))
            throw new InvalidOperationException("The current user's Local AppData directory could not be resolved.");
        return Path.GetFullPath(Path.Combine(localAppData, "Jarvis", "Build"));
    }

    public string GetProjectPath(string projectId) =>
        Path.GetFullPath(Path.Combine(GetBuildsRoot(), projectId));
}

public sealed class StaticBuildWriteFileExecutor : IToolExecutor
{
    private readonly AuthorizationService _authorizationService;
    private readonly IStaticBuildLocationProvider _locationProvider;
    private readonly IClock _clock;

    public StaticBuildWriteFileExecutor(
        AuthorizationService authorizationService,
        IStaticBuildLocationProvider? locationProvider = null,
        IClock? clock = null)
    {
        _authorizationService = authorizationService ?? throw new ArgumentNullException(nameof(authorizationService));
        _locationProvider = locationProvider ?? new CurrentUserStaticBuildLocationProvider();
        _clock = clock ?? SystemClock.Instance;
    }

    public string ToolId => "build.write_file";

    public async Task<ExecutionReceiptDto> ExecuteAsync(
        VerifiedAuthorization authorization,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(authorization);
        cancellationToken.ThrowIfCancellationRequested();
        var startedAt = _clock.UtcNow.ToString("O");
        _authorizationService.Consume(authorization, authorization.StepId);

        if (!ReadString(authorization.CanonicalArgs, "project_id", out var projectId)
            || !StaticBuildCatalog.IsSafeProjectId(projectId)
            || !ReadString(authorization.CanonicalArgs, "relative_path", out var relativePath)
            || !StaticBuildCatalog.IsSafeRelativePath(relativePath)
            || !ReadString(authorization.CanonicalArgs, "content", out var content)
            || content.Length == 0)
        {
            return Failure(authorization, startedAt, "The build file arguments are invalid or unsafe.");
        }

        var projectPath = _locationProvider.GetProjectPath(projectId);
        var outputPath = Path.GetFullPath(
            Path.Combine(projectPath, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        var projectPrefix = Path.TrimEndingDirectorySeparator(projectPath) + Path.DirectorySeparatorChar;
        if (!outputPath.StartsWith(projectPrefix, StringComparison.OrdinalIgnoreCase))
            return Failure(authorization, startedAt, "The build file destination escaped the project workspace.");

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
            var tempPath = outputPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            await File.WriteAllTextAsync(tempPath, content, new UTF8Encoding(false), cancellationToken).ConfigureAwait(false);
            if (File.Exists(outputPath))
                File.Delete(outputPath);
            File.Move(tempPath, outputPath);
            return new ExecutionReceiptDto(
                1,
                authorization.StepId,
                authorization.AuthId,
                startedAt,
                _clock.UtcNow.ToString("O"),
                0,
                true,
                $"Wrote static website file '{relativePath}'.",
                string.Empty);
        }
        catch (Exception exception) when (
            exception is IOException
            or UnauthorizedAccessException
            or ArgumentException
            or NotSupportedException)
        {
            return Failure(authorization, startedAt, $"Static build file write failed: {exception.Message}");
        }
    }

    private static bool ReadString(
        IReadOnlyDictionary<string, object?> args,
        string name,
        out string value)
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

    private ExecutionReceiptDto Failure(
        VerifiedAuthorization authorization,
        string startedAt,
        string error) =>
        new(1, authorization.StepId, authorization.AuthId, startedAt, _clock.UtcNow.ToString("O"),
            1, false, string.Empty, error);
}
