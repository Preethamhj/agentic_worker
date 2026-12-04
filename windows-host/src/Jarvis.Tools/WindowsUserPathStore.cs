namespace Jarvis.Tools;

/// <summary>Uses the .NET current-user environment APIs to access the user's PATH registry value.</summary>
public sealed class WindowsUserPathStore : IUserPathStore
{
    public string? ReadUserPath()
    {
        EnsureWindows();
        return Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.User);
    }

    public void WriteUserPath(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        EnsureWindows();
        Environment.SetEnvironmentVariable("Path", value, EnvironmentVariableTarget.User);
    }

    private static void EnsureWindows()
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("The current-user PATH registry value is available only on Windows.");
    }
}
