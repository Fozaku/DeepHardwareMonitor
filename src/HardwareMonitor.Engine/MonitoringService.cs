using HardwareMonitor.Core.Abstractions;
using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Engine;

/// <summary>
/// Coordinates provider initialization, discovery and sampling. Provider failures are
/// isolated: a failing provider never crashes the application.
/// </summary>
public sealed class MonitoringService : IMonitoringService
{
    private readonly IReadOnlyList<IHardwareProvider> _providers;
    private readonly SensorNormalizer _normalizer;
    private readonly TimeSpan _staleAfter;
    private readonly TimeProvider _timeProvider;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly SensorStateStore _stateStore = new();

    private IReadOnlyList<ProviderStatus> _providerStatuses;
    private IReadOnlyList<HardwareDevice> _devices = [];
    private IReadOnlyList<SensorReading> _latestReadings = [];
    private DateTimeOffset? _lastUpdated;

    public MonitoringService(
        IEnumerable<IHardwareProvider> providers,
        SensorNormalizer? normalizer = null,
        TimeSpan? staleAfter = null,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(providers);

        _providers = providers.ToList();
        _normalizer = normalizer ?? new SensorNormalizer();
        _staleAfter = staleAfter ?? TimeSpan.FromSeconds(5);
        _timeProvider = timeProvider ?? TimeProvider.System;
        _providerStatuses = _providers
            .Select(provider => new ProviderStatus
            {
                ProviderId = provider.ProviderId,
                ProviderVersion = provider.ProviderVersion,
                State = ProviderState.NotInitialized,
                Timestamp = Now,
            })
            .ToList();
    }

    public IReadOnlyList<ProviderStatus> ProviderStatuses => _providerStatuses;

    public IReadOnlyList<HardwareDevice> Devices => _devices;

    public IReadOnlyList<SensorReading> LatestReadings => _latestReadings;

    public DateTimeOffset? LastUpdated => _lastUpdated;

    public SensorStateStore StateStore => _stateStore;

    public event EventHandler? StateUpdated;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var statuses = new List<ProviderStatus>(_providers.Count);
            var devices = new List<HardwareDevice>();

            foreach (var provider in _providers)
            {
                statuses.Add(CreateStatus(provider, ProviderState.Initializing, "Initializing"));

                try
                {
                    var status = await provider.InitializeAsync(cancellationToken).ConfigureAwait(false);
                    if (status is null)
                    {
                        statuses[^1] = CreateStatus(provider, ProviderState.Failed, "Provider returned no status");
                        continue;
                    }

                    status = status with
                    {
                        ProviderId = string.IsNullOrWhiteSpace(status.ProviderId) ? provider.ProviderId : status.ProviderId,
                        ProviderVersion = status.ProviderVersion ?? provider.ProviderVersion,
                        Timestamp = status.Timestamp == default ? Now : status.Timestamp,
                    };
                    statuses[^1] = status;

                    if (!status.IsOperational)
                    {
                        continue;
                    }

                    var discovered = await provider.DiscoverAsync(cancellationToken).ConfigureAwait(false)
                        ?? throw new InvalidOperationException("Provider returned no device list.");

                    foreach (var device in discovered)
                    {
                        if (device is null || string.IsNullOrWhiteSpace(device.HardwareId))
                        {
                            continue;
                        }

                        devices.Add(device with
                        {
                            Provider = string.IsNullOrWhiteSpace(device.Provider) ? provider.ProviderId : device.Provider,
                            ProviderVersion = device.ProviderVersion ?? provider.ProviderVersion,
                        });
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    statuses[^1] = CreateStatus(provider, ProviderState.Failed, "Initialization cancelled");
                    PublishStatuses(statuses);
                    throw;
                }
                catch (Exception ex)
                {
                    statuses[^1] = CreateStatus(provider, ProviderState.Failed, $"Initialization failed: {ex.Message}");
                }
            }

            _providerStatuses = statuses;
            _devices = devices;
        }
        finally
        {
            _gate.Release();
        }

        StateUpdated?.Invoke(this, EventArgs.Empty);
    }

    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var now = Now;
            var statuses = _providerStatuses.ToList();
            var readings = new List<SensorReading>();

            for (var index = 0; index < _providers.Count; index++)
            {
                var provider = _providers[index];
                var status = statuses[index];
                if (!status.IsOperational)
                {
                    continue;
                }

                try
                {
                    var providerReadings = await provider.ReadSensorsAsync(cancellationToken).ConfigureAwait(false)
                        ?? throw new InvalidOperationException("Provider returned no sensor list.");

                    var normalized = _normalizer.NormalizeMany(providerReadings, now, _staleAfter);
                    readings.AddRange(normalized);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    statuses[index] = status with
                    {
                        State = ProviderState.Failed,
                        Message = $"Sensor read failed: {ex.Message}",
                        Timestamp = now,
                    };
                }
            }

            _providerStatuses = statuses;
            _latestReadings = readings;
            _stateStore.Update(readings);
            _lastUpdated = now;
        }
        finally
        {
            _gate.Release();
        }

        StateUpdated?.Invoke(this, EventArgs.Empty);
    }

    private DateTimeOffset Now => _timeProvider.GetUtcNow();

    private ProviderStatus CreateStatus(IHardwareProvider provider, ProviderState state, string message) =>
        new()
        {
            ProviderId = provider.ProviderId,
            ProviderVersion = provider.ProviderVersion,
            State = state,
            Message = message,
            Timestamp = Now,
        };

    private void PublishStatuses(List<ProviderStatus> statuses)
    {
        _providerStatuses = statuses;
    }
}
