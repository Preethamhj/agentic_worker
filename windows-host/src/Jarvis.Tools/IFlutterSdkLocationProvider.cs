namespace Jarvis.Tools;

/// <summary>Resolves the fixed per-user Flutter SDK install directory.</summary>
public interface IFlutterSdkLocationProvider
{
    string GetInstallPath();
}

/// <summary>Places Flutter under the current user's Local AppData directory.</summary>
public sealed class CurrentUserFlutterSdkLocationProvider : IFlutterSdkLocationProvider
{
    public string GetInstallPath()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localAppData))
            throw new InvalidOperationException("The current user's Local AppData directory could not be resolved.");
        return Path.GetFullPath(Path.Combine(localAppData, "Jarvis", "Tools", "flutter"));
    }
}
