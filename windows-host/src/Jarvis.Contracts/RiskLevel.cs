namespace Jarvis.Contracts;

/// <summary>Combines policy and advisory risks without allowing a downgrade.</summary>
public static class RiskLevel
{
    /// <summary>Returns the higher risk; unrecognized values are treated as high.</summary>
    public static string Max(string? first, string? second)
    {
        var maximum = Math.Max(Parse(first), Parse(second));
        return maximum switch
        {
            1 => "low",
            2 => "medium",
            _ => "high"
        };
    }

    private static int Parse(string? risk) => risk?.ToLowerInvariant() switch
    {
        "low" => 1,
        "medium" => 2,
        "high" => 3,
        _ => 3
    };
}
