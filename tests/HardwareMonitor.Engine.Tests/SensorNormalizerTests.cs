using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Engine.Tests;

public sealed class SensorNormalizerTests
{
    private readonly SensorNormalizer _normalizer = new();
    private static readonly TimeSpan StaleAfter = TimeSpan.FromSeconds(5);

    [Fact]
    public void Normalize_AvailableReading_PreservesValueAndProvenance()
    {
        var reading = TestReadings.Reading(value: 61.5) with
        {
            Name = "  CPU Package  ",
            SensorType = "temperature",
            Unit = "celsius",
        };

        var normalized = _normalizer.Normalize(reading, TestReadings.Now, StaleAfter);

        Assert.True(normalized.IsAvailable);
        Assert.False(normalized.IsStale);
        Assert.Equal(61.5, normalized.Value);
        Assert.Equal("CPU Package", normalized.Name);
        Assert.Equal(SensorTypes.Temperature, normalized.SensorType);
        Assert.Equal(Units.Celsius, normalized.Unit);
        Assert.Equal(reading.Provider, normalized.Provider);
        Assert.Equal(reading.ProviderVersion, normalized.ProviderVersion);
        Assert.Equal(reading.NativeSensorId, normalized.NativeSensorId);
        Assert.Equal(reading.Quality, normalized.Quality);
        Assert.Equal(reading.ValueOrigin, normalized.ValueOrigin);
        Assert.Equal(reading.Timestamp, normalized.Timestamp);
    }

    [Fact]
    public void Normalize_ZeroValue_IsTreatedAsGenuineReading()
    {
        var reading = TestReadings.Reading(value: 0, sensorType: "Fan", unit: "RPM");

        var normalized = _normalizer.Normalize(reading, TestReadings.Now, StaleAfter);

        Assert.True(normalized.IsAvailable);
        Assert.Equal(0, normalized.Value);
        Assert.False(normalized.IsStale);
    }

    [Fact]
    public void Normalize_MissingValue_MarksUnavailableWithoutInventingZero()
    {
        var reading = TestReadings.Reading(value: null, isAvailable: true);

        var normalized = _normalizer.Normalize(reading, TestReadings.Now, StaleAfter);

        Assert.False(normalized.IsAvailable);
        Assert.Null(normalized.Value);
        Assert.Contains("Value not reported", normalized.AvailabilityNote);
    }

    [Fact]
    public void Normalize_ProviderMarkedUnavailable_ClearsValueAndKeepsNote()
    {
        var reading = TestReadings.Reading(value: 42, isAvailable: false) with
        {
            AvailabilityNote = "Access denied",
        };

        var normalized = _normalizer.Normalize(reading, TestReadings.Now, StaleAfter);

        Assert.False(normalized.IsAvailable);
        Assert.Null(normalized.Value);
        Assert.Contains("Access denied", normalized.AvailabilityNote);
        Assert.Contains("Marked unavailable by provider", normalized.AvailabilityNote);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void Normalize_NonFiniteValue_MarksUnavailable(double value)
    {
        var reading = TestReadings.Reading(value: value);

        var normalized = _normalizer.Normalize(reading, TestReadings.Now, StaleAfter);

        Assert.False(normalized.IsAvailable);
        Assert.Null(normalized.Value);
        Assert.Contains("Non-finite", normalized.AvailabilityNote);
    }

    [Fact]
    public void Normalize_OldTimestamp_MarksStaleButPreservesValue()
    {
        var reading = TestReadings.Reading(
            value: 55,
            timestamp: TestReadings.Now - TimeSpan.FromSeconds(10));

        var normalized = _normalizer.Normalize(reading, TestReadings.Now, StaleAfter);

        Assert.True(normalized.IsAvailable);
        Assert.True(normalized.IsStale);
        Assert.Equal(55, normalized.Value);
        Assert.Contains("Stale", normalized.AvailabilityNote);
    }

    [Fact]
    public void Normalize_DefaultTimestamp_MarksStale()
    {
        var reading = TestReadings.Reading() with { Timestamp = default };

        var normalized = _normalizer.Normalize(reading, TestReadings.Now, StaleAfter);

        Assert.True(normalized.IsStale);
    }

    [Theory]
    [InlineData("", Units.None)]
    [InlineData("  ", Units.None)]
    [InlineData("  w ", Units.Watt)]
    [InlineData("Amp", Units.Ampere)]
    [InlineData("custom-unit", "custom-unit")]
    public void CanonicalUnit_ResolvesAliasesAndBlank(string input, string expected)
    {
        Assert.Equal(expected, SensorNormalizer.CanonicalUnit(input));
    }

    [Fact]
    public void CanonicalSensorType_ResolvesBlankAndCase()
    {
        Assert.Equal(SensorTypes.Other, SensorNormalizer.CanonicalSensorType(null));
        Assert.Equal(SensorTypes.Clock, SensorNormalizer.CanonicalSensorType(" clock "));
        Assert.Equal("Custom", SensorNormalizer.CanonicalSensorType(" Custom "));
    }

    [Theory]
    [InlineData("SensorId")]
    [InlineData("HardwareId")]
    [InlineData("Name")]
    [InlineData("Provider")]
    public void Normalize_BlankRequiredIdentity_Throws(string field)
    {
        var reading = TestReadings.Reading();
        reading = field switch
        {
            "SensorId" => reading with { SensorId = " " },
            "HardwareId" => reading with { HardwareId = "" },
            "Name" => reading with { Name = " " },
            "Provider" => reading with { Provider = "" },
            _ => throw new InvalidOperationException(),
        };

        Assert.Throws<ArgumentException>(() => _normalizer.Normalize(reading, TestReadings.Now, StaleAfter));
    }

    [Fact]
    public void NormalizeMany_NormalizesEveryReadingInOrder()
    {
        var readings = new[]
        {
            TestReadings.Reading(value: 10, sensorId: "p:h/1"),
            TestReadings.Reading(value: null, sensorId: "p:h/2"),
        };

        var normalized = _normalizer.NormalizeMany(readings, TestReadings.Now, StaleAfter);

        Assert.Equal(2, normalized.Count);
        Assert.Equal("p:h/1", normalized[0].SensorId);
        Assert.True(normalized[0].IsAvailable);
        Assert.Equal("p:h/2", normalized[1].SensorId);
        Assert.False(normalized[1].IsAvailable);
        Assert.Null(normalized[1].Value);
    }
}
