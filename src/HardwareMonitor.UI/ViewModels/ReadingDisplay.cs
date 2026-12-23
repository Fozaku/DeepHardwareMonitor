using System.Globalization;
using Avalonia.Media;
using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.UI.ViewModels;

internal static class ReadingDisplay
{
    public static readonly IBrush LiveBrush = new SolidColorBrush(Color.Parse("#22D3EE"));
    public static readonly IBrush PrimaryBrush = new SolidColorBrush(Color.Parse("#E6EDF3"));
    public static readonly IBrush OkGreenBrush = new SolidColorBrush(Color.Parse("#10B981"));
    public static readonly IBrush WarningBrush = new SolidColorBrush(Color.Parse("#F59E0B"));
    public static readonly IBrush ErrorBrush = new SolidColorBrush(Color.Parse("#EF4444"));
    public static readonly IBrush MutedBrush = new SolidColorBrush(Color.Parse("#94A3B8"));
    public static readonly IBrush IndigoBrush = new SolidColorBrush(Color.Parse("#818CF8"));
    public static readonly IBrush PCoreBadgeBg = new SolidColorBrush(Color.Parse("#123644"));
    public static readonly IBrush ECoreBadgeBg = new SolidColorBrush(Color.Parse("#1E2440"));
    public static readonly IBrush LiveBadgeBg = new SolidColorBrush(Color.Parse("#0D2F3A"));
    public static readonly IBrush WarnBadgeBg = new SolidColorBrush(Color.Parse("#36260B"));
    public static readonly IBrush ErrorBadgeBg = new SolidColorBrush(Color.Parse("#3B1419"));
    public static readonly IBrush MutedBadgeBg = new SolidColorBrush(Color.Parse("#1B222E"));

    public static double ConvertValue(double value, string unit, bool useFahrenheit)
    {
        if (useFahrenheit && string.Equals(unit, Units.Celsius, StringComparison.Ordinal))
        {
            return value * 9.0 / 5.0 + 32.0;
        }

        return value;
    }

    public static string DisplayUnit(string unit, bool useFahrenheit)
    {
        if (useFahrenheit && string.Equals(unit, Units.Celsius, StringComparison.Ordinal))
        {
            return "°F";
        }

        return unit;
    }

    public static string Value(SensorReading reading, bool useFahrenheit = false) =>
        reading.IsAvailable && reading.Value is { } value
            ? ConvertValue(value, reading.Unit, useFahrenheit).ToString("0.##", CultureInfo.InvariantCulture)
            : "Unavailable";

    public static string FormatNumber(double value, string unit, bool useFahrenheit = false)
    {
        var converted = ConvertValue(value, unit, useFahrenheit);
        var displayUnit = DisplayUnit(unit, useFahrenheit);
        return string.IsNullOrWhiteSpace(displayUnit)
            ? converted.ToString("0.##", CultureInfo.InvariantCulture)
            : $"{converted:0.##} {displayUnit}";
    }

    public static string Status(SensorReading reading)
    {
        if (!reading.IsAvailable || reading.Value is null)
        {
            return "Unavailable";
        }

        if (reading.IsStale)
        {
            return "Stale";
        }

        if (reading.Quality == ReadingQuality.SuspectZero)
        {
            return "Check";
        }

        if (reading.Quality == ReadingQuality.ProviderError)
        {
            return "Error";
        }

        return "Live";
    }

    /// <summary>
    /// Compact status badge text. Availability filters keep using <see cref="Status"/>;
    /// this only distinguishes why an unavailable reading has no value.
    /// </summary>
    public static string Badge(SensorReading reading)
    {
        if (!reading.IsAvailable || reading.Value is null)
        {
            var note = reading.AvailabilityNote ?? string.Empty;
            if (note.Contains("admin", StringComparison.OrdinalIgnoreCase)
                || note.Contains("elevat", StringComparison.OrdinalIgnoreCase))
            {
                return "Admin";
            }

            if (note.Contains("driver", StringComparison.OrdinalIgnoreCase))
            {
                return "Driver";
            }

            return "Unavailable";
        }

        return Status(reading);
    }

    public static IBrush StatusBrush(SensorReading reading)
    {
        if (!reading.IsAvailable || reading.Value is null)
        {
            return MutedBrush;
        }

        if (reading.IsStale)
        {
            return WarningBrush;
        }

        if (reading.Quality is ReadingQuality.SuspectZero or ReadingQuality.ProviderError)
        {
            return WarningBrush;
        }

        return LiveBrush;
    }

    public static IBrush StatusBadgeBackground(SensorReading reading)
    {
        if (!reading.IsAvailable || reading.Value is null)
        {
            return MutedBadgeBg;
        }

        if (reading.IsStale || reading.Quality == ReadingQuality.SuspectZero)
        {
            return WarnBadgeBg;
        }

        if (reading.Quality == ReadingQuality.ProviderError)
        {
            return ErrorBadgeBg;
        }

        return LiveBadgeBg;
    }

    public static IBrush TemperatureBrush(double? celsius)
    {
        if (celsius is not { } temp)
        {
            return MutedBrush;
        }

        if (temp >= 88)
        {
            return ErrorBrush;
        }

        if (temp >= 72)
        {
            return WarningBrush;
        }

        return LiveBrush;
    }

    public static string Timestamp(SensorReading reading) =>
        reading.Timestamp == default
            ? "—"
            : reading.Timestamp.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture);

    public static string OptionalValue(double? value, string unit, bool useFahrenheit = false) =>
        value is { } number
            ? ConvertValue(number, unit, useFahrenheit).ToString("0.##", CultureInfo.InvariantCulture)
            : "—";
}
