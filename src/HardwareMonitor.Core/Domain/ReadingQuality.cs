namespace HardwareMonitor.Core.Domain;

/// <summary>
/// Quality classifications for readings. They describe how a value was obtained or
/// whether it needs review; they do not change the value.
/// </summary>
public static class ReadingQuality
{
    public const string Measured = "measured";
    public const string OsReported = "os-reported";
    public const string Derived = "derived";
    public const string ProviderError = "error";

    /// <summary>
    /// The provider reported a value that is not plausible for the sensor context,
    /// such as 0 W from a loaded CPU power counter. Keep the value but flag it for
    /// review instead of presenting it as reliable.
    /// </summary>
    public const string SuspectZero = "suspect-zero";
}
