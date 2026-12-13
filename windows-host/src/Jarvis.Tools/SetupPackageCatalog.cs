using System.Text.Json;

namespace Jarvis.Tools;

/// <summary>One reviewed package definition resolved only from the maintained setup catalog.</summary>
public sealed record SetupPackageDefinition(
    string PackageId,
    string DisplayName,
    string Version,
    string SourceType,
    Uri? ArchiveUri,
    string ArchiveSha256,
    string ArchiveRoot,
    string Host,
    string PathPrefix,
    IReadOnlyList<string> InstallLaunchers,
    bool AddsUserPath,
    bool ExecutionEnabled);

/// <summary>Loads and validates the package catalog used for typed setup operations.</summary>
public sealed class SetupPackageCatalog
{
    private readonly IReadOnlyDictionary<string, SetupPackageDefinition> _packages;
    public IReadOnlyCollection<SetupPackageDefinition> Packages => _packages.Values.ToArray();

    private SetupPackageCatalog(IReadOnlyDictionary<string, SetupPackageDefinition> packages)
    {
        _packages = packages;
    }

    public static SetupPackageCatalog FromFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return FromJson(File.ReadAllText(path));
    }

    public static SetupPackageCatalog FromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("schema_version", out var version)
            || version.ValueKind != JsonValueKind.Number
            || version.GetInt32() != 1
            || !root.TryGetProperty("packages", out var packages)
            || packages.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidDataException("Invalid package catalog schema.");
        }

        var parsed = new Dictionary<string, SetupPackageDefinition>(StringComparer.Ordinal);
        foreach (var entry in packages.EnumerateArray())
        {
            var package = ParsePackage(entry);
            if (!parsed.TryAdd(package.PackageId, package))
                throw new InvalidDataException($"Duplicate package ID '{package.PackageId}'.");
        }
        return new SetupPackageCatalog(parsed);
    }

    public bool TryResolve(string packageId, out SetupPackageDefinition? package)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageId);
        return _packages.TryGetValue(packageId, out package);
    }

    public static bool IsWithinJarvisToolsRoot(string destination, string jarvisToolsRoot)
    {
        try
        {
            var root = Path.GetFullPath(jarvisToolsRoot);
            var target = Path.GetFullPath(destination);
            var prefix = Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar;
            return target.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                && target.Length > root.Length
                && !target.Contains("..", StringComparison.Ordinal);
        }
        catch (Exception exception) when (
            exception is ArgumentException
            or IOException
            or NotSupportedException)
        {
            return false;
        }
    }

    private static SetupPackageDefinition ParsePackage(JsonElement entry)
    {
        if (entry.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Package catalog entries must be objects.");

        var packageId = RequiredString(entry, "package_id");
        var displayName = RequiredString(entry, "display_name");
        var packageVersion = RequiredString(entry, "version");
        var sourceType = RequiredString(entry, "source_type");
        if (sourceType is not ("network" or "offline"))
            throw new InvalidDataException("Package source_type must be network or offline.");
        var sha256 = RequiredString(entry, "archive_sha256");
        var archiveRoot = RequiredString(entry, "archive_root");
        var host = string.Empty;
        var pathPrefix = string.Empty;
        Uri? archiveUri = null;
        if (sourceType == "network")
        {
            var archiveUrl = RequiredString(entry, "archive_url");
            host = RequiredString(entry, "host");
            pathPrefix = RequiredString(entry, "path_prefix");
            if (!Uri.TryCreate(archiveUrl, UriKind.Absolute, out archiveUri)
                || archiveUri.Scheme != Uri.UriSchemeHttps
                || archiveUri.Port != 443
                || !string.Equals(archiveUri.Host, host, StringComparison.OrdinalIgnoreCase)
                || !string.IsNullOrEmpty(archiveUri.UserInfo)
                || !string.IsNullOrEmpty(archiveUri.Query)
                || !string.IsNullOrEmpty(archiveUri.Fragment)
                || !archiveUri.AbsolutePath.StartsWith(pathPrefix, StringComparison.Ordinal))
            {
                throw new InvalidDataException("Package archive URL must be a fixed credential-free HTTPS URL.");
            }
        }

        if (!System.Text.RegularExpressions.Regex.IsMatch(
                packageId,
                @"\A[a-z0-9](?:[a-z0-9_-]{0,62}[a-z0-9])?\z",
                System.Text.RegularExpressions.RegexOptions.CultureInvariant))
        {
            throw new InvalidDataException("Invalid package ID.");
        }
        if (!System.Text.RegularExpressions.Regex.IsMatch(
                sha256,
                @"\A[0-9a-fA-F]{64}\z",
                System.Text.RegularExpressions.RegexOptions.CultureInvariant))
        {
            throw new InvalidDataException("Package archive SHA-256 is invalid.");
        }
        if (archiveRoot is ".." || archiveRoot.Contains('/') || archiveRoot.Contains('\\'))
            throw new InvalidDataException("Package archive root must be a safe relative directory name.");

        if (!entry.TryGetProperty("install_launchers", out var launchersElement)
            || launchersElement.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidDataException("Package install_launchers must be a list.");
        }
        var launchers = new List<string>();
        foreach (var launcher in launchersElement.EnumerateArray())
        {
            var path = launcher.ValueKind == JsonValueKind.String ? launcher.GetString() : null;
            if (string.IsNullOrWhiteSpace(path) || IsUnsafeRelativePath(path))
                throw new InvalidDataException("Package launcher must be a safe relative path.");
            launchers.Add(path);
        }
        if (launchers.Count == 0)
            throw new InvalidDataException("Package install_launchers cannot be empty.");

        if (!entry.TryGetProperty("adds_user_path", out var addsPath)
            || addsPath.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            throw new InvalidDataException("Package adds_user_path must be a boolean.");
        }
        if (!entry.TryGetProperty("execution_enabled", out var executionEnabled)
            || executionEnabled.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            throw new InvalidDataException("Package execution_enabled must be a boolean.");
        }

        return new SetupPackageDefinition(
            packageId,
            displayName,
            packageVersion,
            sourceType,
            archiveUri,
            sha256.ToLowerInvariant(),
            archiveRoot,
            host,
            pathPrefix,
            launchers,
            addsPath.GetBoolean(),
            executionEnabled.GetBoolean());
    }

    private static string RequiredString(JsonElement entry, string name)
    {
        if (!entry.TryGetProperty(name, out var value)
            || value.ValueKind != JsonValueKind.String
            || string.IsNullOrWhiteSpace(value.GetString()))
        {
            throw new InvalidDataException($"Package catalog field '{name}' is required.");
        }
        return value.GetString()!;
    }

    private static bool IsUnsafeRelativePath(string path)
    {
        var normalized = path.Replace('\\', '/');
        var parts = normalized.Split('/');
        return normalized.StartsWith('/')
            || normalized.Contains(':')
            || parts.Any(part => part is "" or "." or "..");
    }
}
