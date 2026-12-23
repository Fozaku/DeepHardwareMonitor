namespace HardwareMonitor.Engine.Tests;

public sealed class SensorStateStoreTests
{
    [Fact]
    public void Update_TracksLatestMinMaxAndIgnoresUnavailableValues()
    {
        var store = new SensorStateStore();

        store.Update([TestReadings.Reading(value: 40, sensorId: "p:h/temp")]);
        store.Update([TestReadings.Reading(value: 65, sensorId: "p:h/temp")]);
        store.Update([TestReadings.Reading(value: 55, sensorId: "p:h/temp")]);
        store.Update([TestReadings.Reading(value: null, isAvailable: false, sensorId: "p:h/temp")]);

        Assert.True(store.TryGet("p:h/temp", out var state));
        Assert.NotNull(state);
        Assert.Equal(40, state!.Minimum);
        Assert.Equal(65, state.Maximum);
        Assert.Equal(3, state.ValidSampleCount);
        Assert.Null(state.Latest.Value);
        Assert.False(state.Latest.IsAvailable);
    }

    [Fact]
    public void Update_UnavailableFirstReading_HasNoSessionStatistics()
    {
        var store = new SensorStateStore();

        store.Update([TestReadings.Reading(value: null, isAvailable: false, sensorId: "p:h/temp")]);

        Assert.True(store.TryGet("p:h/temp", out var state));
        Assert.Null(state!.Minimum);
        Assert.Null(state.Maximum);
        Assert.Equal(0, state.ValidSampleCount);
        Assert.Equal(0, Assert.Single(store.Snapshot()).ValidSampleCount);
    }

    [Fact]
    public void Clear_RemovesAllStates()
    {
        var store = new SensorStateStore();
        store.Update([TestReadings.Reading(sensorId: "p:h/temp")]);

        store.Clear();

        Assert.Empty(store.Snapshot());
        Assert.False(store.TryGet("p:h/temp", out _));
    }
}
