namespace Jarvis.Tools;

/// <summary>Reads and writes only the current user's PATH value.</summary>
public interface IUserPathStore
{
    string? ReadUserPath();

    void WriteUserPath(string value);
}
