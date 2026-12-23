namespace HardwareMonitor.Core.Domain;

/// <summary>
/// Describes how a reading was obtained so that facts and interpretation stay separate.
/// </summary>
public enum ValueOrigin
{
    Unknown = 0,
    Measured,
    FirmwareReported,
    OsReported,
    Decoded,
    Derived,
}
