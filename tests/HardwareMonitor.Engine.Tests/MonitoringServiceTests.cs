using HardwareMonitor.Core.Abstractions;
using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Engine.Tests;

public sealed class MonitoringServiceTests
{
    private static readonly TimeSpan StaleAfter = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task Initialize_ThenRefresh_ExposesDevicesAndNormalizedReadings()
    {
        var provider = new FakeProvider("fake")
        {
            Devices = [CreateDevice("fake", "CPU")],
            Readings = [TestReadings.Reading(value: 52.5, sensorId: "fake:hw/temp")],
        };
        var time = new ManualTimeProvider(TestReadings.Now);
        var service = new MonitoringService([provider], staleAfter: StaleAfter, timeProvider: time);
        var updateCount = 0;
        service.StateUpdated += (_, _) => updateCount++;

        await service.InitializeAsync();
        await service.RefreshAsync();

        Assert.Equal(2, updateCount);
        Assert.Equal(ProviderState.Ready, Assert.Single(service.ProviderStatuses).State);
        Assert.Equal("CPU", Assert.Single(service.Devices).Name);
        var reading = Assert.Single(service.LatestReadings);
        Assert.Equal(52.5, reading.Value);
        Assert.True(reading.IsAvailable);
        Assert.Equal(TestReadings.Now, service.LastUpdated);
        Assert.Equal(TestReadings.Now, time.Now);
    }

    [Fact]
    public async Task Refresh_MissingValues_RemainUnavailable()
    {
        var provider = new FakeProvider("fake")
        {
            Devices = [CreateDevice("fake", "CPU")],
            Readings =
            [
                TestReadings.Reading(value: null, isAvailable: true, sensorId: "fake:hw/missing"),
                TestReadings.Reading(value: 0, isAvailable: true, sensorId: "fake:hw/zero"),
            ],
        };
        var service = new MonitoringService([provider], staleAfter: StaleAfter, timeProvider: new ManualTimeProvider(TestReadings.Now));

        await service.InitializeAsync();
        await service.RefreshAsync();

        var missing = service.LatestReadings.Single(reading => reading.SensorId == "fake:hw/missing");
        Assert.False(missing.IsAvailable);
        Assert.Null(missing.Value);

        var zero = service.LatestReadings.Single(reading => reading.SensorId == "fake:hw/zero");
        Assert.True(zero.IsAvailable);
        Assert.Equal(0, zero.Value);
    }

    [Fact]
    public async Task Initialize_ProviderThrows_IsIsolatedAndOtherProviderStillWorks()
    {
        var failing = new FakeProvider("broken") { InitializeException = new InvalidOperationException("driver missing") };
        var working = new FakeProvider("good")
        {
            Devices = [CreateDevice("good", "GPU")],
            Readings = [TestReadings.Reading(sensorId: "good:hw/temp")],
        };
        var service = new MonitoringService([failing, working], staleAfter: StaleAfter, timeProvider: new ManualTimeProvider(TestReadings.Now));

        await service.InitializeAsync();
        await service.RefreshAsync();

        var statuses = service.ProviderStatuses;
        Assert.Equal(ProviderState.Failed, statuses.Single(status => status.ProviderId == "broken").State);
        Assert.Contains("driver missing", statuses.Single(status => status.ProviderId == "broken").Message);
        Assert.Equal(ProviderState.Ready, statuses.Single(status => status.ProviderId == "good").State);
        Assert.Single(service.Devices);
        Assert.Single(service.LatestReadings);
    }

    [Fact]
    public async Task Refresh_ProviderThrows_MarksFailedAndDropsItsReadings()
    {
        var provider = new FakeProvider("fake")
        {
            Devices = [CreateDevice("fake", "CPU")],
            Readings = [TestReadings.Reading(sensorId: "fake:hw/temp")],
        };
        var service = new MonitoringService([provider], staleAfter: StaleAfter, timeProvider: new ManualTimeProvider(TestReadings.Now));

        await service.InitializeAsync();
        await service.RefreshAsync();
        Assert.Single(service.LatestReadings);

        provider.ReadException = new InvalidOperationException("sensor read timeout");
        await service.RefreshAsync();

        Assert.Equal(ProviderState.Failed, Assert.Single(service.ProviderStatuses).State);
        Assert.Contains("sensor read timeout", Assert.Single(service.ProviderStatuses).Message);
        Assert.Empty(service.LatestReadings);
    }

    [Fact]
    public async Task Initialize_NullDeviceList_TreatedAsFailure()
    {
        var provider = new FakeProvider("fake") { ReturnNullDevices = true };
        var service = new MonitoringService([provider], staleAfter: StaleAfter, timeProvider: new ManualTimeProvider(TestReadings.Now));

        await service.InitializeAsync();

        Assert.Equal(ProviderState.Failed, Assert.Single(service.ProviderStatuses).State);
    }

    [Fact]
    public async Task Refresh_MalformedReadingFromProvider_MarksProviderFailed()
    {
        var provider = new FakeProvider("fake")
        {
            Devices = [CreateDevice("fake", "CPU")],
            Readings = [TestReadings.Reading(sensorId: " ")]
        };
        var service = new MonitoringService([provider], staleAfter: StaleAfter, timeProvider: new ManualTimeProvider(TestReadings.Now));

        await service.InitializeAsync();
        await service.RefreshAsync();

        Assert.Equal(ProviderState.Failed, Assert.Single(service.ProviderStatuses).State);
        Assert.Empty(service.LatestReadings);
    }

    [Fact]
    public async Task Refresh_FailedProvider_RecoversAfterRecoveryInterval()
    {
        var provider = new FakeProvider("fake")
        {
            Devices = [CreateDevice("fake", "CPU")],
            Readings = [TestReadings.Reading(sensorId: "fake:hw/temp")],
        };
        var time = new ManualTimeProvider(TestReadings.Now);
        var service = new MonitoringService(
            [provider],
            staleAfter: StaleAfter,
            timeProvider: time,
            recoveryInterval: TimeSpan.FromSeconds(10));

        await service.InitializeAsync();
        await service.RefreshAsync();

        provider.ReadException = new InvalidOperationException("timeout");
        await service.RefreshAsync();
        Assert.Equal(ProviderState.Failed, Assert.Single(service.ProviderStatuses).State);

        provider.ReadException = null;
        time.Now = time.Now.AddSeconds(5);
        await service.RefreshAsync();
        Assert.Equal(ProviderState.Failed, Assert.Single(service.ProviderStatuses).State);

        time.Now = time.Now.AddSeconds(6);
        await service.RefreshAsync();
        Assert.Equal(ProviderState.Ready, Assert.Single(service.ProviderStatuses).State);
        Assert.Single(service.LatestReadings);
        Assert.Single(service.Devices);
    }

    [Fact]
    public async Task Refresh_ProviderInterval_SkipsReadsAndServesCachedReadings()
    {
        var provider = new FakeProvider("fake")
        {
            Devices = [CreateDevice("fake", "CPU")],
            Readings = [TestReadings.Reading(sensorId: "fake:hw/temp")],
        };
        var time = new ManualTimeProvider(TestReadings.Now);
        var service = new MonitoringService(
            [provider],
            staleAfter: TimeSpan.FromSeconds(30),
            timeProvider: time,
            providerIntervals: new Dictionary<string, TimeSpan> { ["fake"] = TimeSpan.FromSeconds(10) });

        await service.InitializeAsync();
        await service.RefreshAsync();
        Assert.Equal(1, provider.ReadCount);
        Assert.Single(service.LatestReadings);

        time.Now = time.Now.AddSeconds(5);
        await service.RefreshAsync();
        Assert.Equal(1, provider.ReadCount);
        Assert.Single(service.LatestReadings);

        time.Now = time.Now.AddSeconds(6);
        await service.RefreshAsync();
        Assert.Equal(2, provider.ReadCount);
        Assert.Single(service.LatestReadings);
    }

    private static HardwareDevice CreateDevice(string provider, string name) =>
        new()
        {
            HardwareId = $"{provider}:hw",
            Name = name,
            Category = HardwareCategory.Cpu,
            Provider = provider,
            ProviderVersion = "1.0.0",
            NativeId = "/hw",
        };

    private sealed class FakeProvider(string providerId) : IHardwareProvider
    {
        public string ProviderId => providerId;
        public string ProviderVersion => "1.0.0";
        public Exception? InitializeException { get; init; }
        public Exception? ReadException { get; set; }
        public bool ReturnNullDevices { get; init; }
        public IReadOnlyList<HardwareDevice> Devices { get; init; } = [];
        public int ReadCount { get; private set; }
        public IReadOnlyList<SensorReading> Readings { get; init; } = [];

        public Task<ProviderStatus> InitializeAsync(CancellationToken cancellationToken)
        {
            if (InitializeException is not null)
            {
                throw InitializeException;
            }

            return Task.FromResult(new ProviderStatus
            {
                ProviderId = ProviderId,
                ProviderVersion = ProviderVersion,
                State = ProviderState.Ready,
                Message = "ok",
                Timestamp = TestReadings.Now,
            });
        }

        public Task<IReadOnlyList<HardwareDevice>> DiscoverAsync(CancellationToken cancellationToken)
        {
            if (ReturnNullDevices)
            {
                return Task.FromResult<IReadOnlyList<HardwareDevice>>(null!);
            }

            return Task.FromResult(Devices);
        }

        public Task<IReadOnlyList<SensorReading>> ReadSensorsAsync(CancellationToken cancellationToken)
        {
            if (ReadException is not null)
            {
                throw ReadException;
            }

            ReadCount++;
            return Task.FromResult(Readings);
        }
    }

    private sealed class ManualTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
