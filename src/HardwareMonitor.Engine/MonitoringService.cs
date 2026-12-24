using HardwareMonitor.Core.Abstractions;
using HardwareMonitor.Core.Domain;

namespace HardwareMonitor.Engine;

/// <summary>
/// Coordinates provider initialization, discovery and sampling. Provider failures are
/// isolated: a failing provider never crashes the application, is retried on a bounded
/// interval, and successful retries restore its devices and readings.
/// </summary>
public sealed class MonitoringService : IMonitoringService
{
    private static readonly TimeSpan DefaultRecoveryInterval = TimeSpan.FromSeconds(15);

    private readonly IReadOnlyList<IHardwareProvider> _providers;
    private readonly SensorNormalizer _normalizer;
    private readonly TimeSpan _staleAfter;
    private readonly TimeSpan _recoveryInterval;
    private readonly IReadOnlyDictionary<string, TimeSpan> _providerIntervals;
    private readonly TimeProvider _timeProvider;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly SensorStateStore _stateStore = new();
    private readonly Dictionary<string, DateTimeOffset> _lastRecoveryAttempt = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTimeOffset> _lastRead = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, IReadOnlyList<SensorReading>> _providerReadings = new(StringComparer.OrdinalIgnoreCase);

    private IReadOnlyList<ProviderStatus> _providerStatuses;
    private IReadOnlyList<HardwareDevice> _devices = [];
    private IReadOnlyList<SensorReading> _latestReadings = [];
    private DateTimeOffset? _lastUpdated;

    public MonitoringService(
        IEnumerable<IHardwareProvider> providers,
        SensorNormalizer? normalizer = null,
        TimeSpan? staleAfter = null,
        TimeProvider? timeProvider = null,
        TimeSpan? recoveryInterval = null,
        IReadOnlyDictionary<string, TimeSpan>? providerIntervals = null)
    {
        ArgumentNullException.ThrowIfNull(providers);

        _providers = providers.ToList();
        _normalizer = normalizer ?? new SensorNormalizer();
        _staleAfter = staleAfter ?? TimeSpan.FromSeconds(5);
        _recoveryInterval = recoveryInterval ?? DefaultRecoveryInterval;
        _providerIntervals = providerIntervals ?? new Dictionary<string, TimeSpan>(StringComparer.OrdinalIgnoreCase);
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
            _lastRecoveryAttempt.Clear();
            _lastRead.Clear();
            _providerReadings.Clear();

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
                        _lastRecoveryAttempt[provider.ProviderId] = Now;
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
                        if (status.State == ProviderState.Failed)
                        {
                            _lastRecoveryAttempt[provider.ProviderId] = Now;
                        }

                        continue;
                    }

                    var discovered = await provider.DiscoverAsync(cancellationToken).ConfigureAwait(false)
                        ?? throw new InvalidOperationException("Provider returned no device list.");
                    devices.AddRange(NormalizeDevices(provider, discovered));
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
                    _lastRecoveryAttempt[provider.ProviderId] = Now;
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
                var providerId = provider.ProviderId;

                if (status.State == ProviderState.Failed)
                {
                    if (!IsRecoveryDue(providerId, now))
                    {
                        AppendCachedReadings(providerId, now, readings);
                        continue;
                    }

                    _lastRecoveryAttempt[providerId] = now;
                    try
                    {
                        var recovered = await provider.InitializeAsync(cancellationToken).ConfigureAwait(false)
                            ?? throw new InvalidOperationException("Provider returned no status");
                        recovered = recovered with
                        {
                            ProviderId = string.IsNullOrWhiteSpace(recovered.ProviderId) ? providerId : recovered.ProviderId,
                            ProviderVersion = recovered.ProviderVersion ?? provider.ProviderVersion,
                            Timestamp = now,
                        };

                        if (!recovered.IsOperational)
                        {
                            statuses[index] = recovered.State == ProviderState.Failed
                                ? recovered with { Message = $"Recovery failed: {recovered.Message}", Timestamp = now }
                                : recovered;
                            _providerReadings.Remove(providerId);
                            _lastRead.Remove(providerId);
                            continue;
                        }

                        var discovered = await provider.DiscoverAsync(cancellationToken).ConfigureAwait(false)
                            ?? throw new InvalidOperationException("Provider returned no device list.");
                        ReplaceProviderDevices(provider, discovered);
                        statuses[index] = recovered;
                        _lastRead.Remove(providerId);
                        _providerReadings.Remove(providerId);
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
                            Message = $"Recovery failed: {ex.Message}",
                            Timestamp = now,
                        };
                        _providerReadings.Remove(providerId);
                        _lastRead.Remove(providerId);
                        continue;
                    }
                }
                else if (!status.IsOperational)
                {
                    AppendCachedReadings(providerId, now, readings);
                    continue;
                }

                if (!IsReadDue(providerId, now))
                {
                    AppendCachedReadings(providerId, now, readings);
                    continue;
                }

                try
                {
                    var providerReadings = await provider.ReadSensorsAsync(cancellationToken).ConfigureAwait(false)
                        ?? throw new InvalidOperationException("Provider returned no sensor list.");

                    var normalized = _normalizer.NormalizeMany(providerReadings, now, _staleAfter);
                    readings.AddRange(normalized);
                    _providerReadings[providerId] = normalized;
                    _lastRead[providerId] = now;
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
                    _lastRecoveryAttempt[providerId] = now;
                    _providerReadings.Remove(providerId);
                    _lastRead.Remove(providerId);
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

    private bool IsRecoveryDue(string providerId, DateTimeOffset now) =>
        !_lastRecoveryAttempt.TryGetValue(providerId, out var last)
        || now - last >= _recoveryInterval;

    private bool IsReadDue(string providerId, DateTimeOffset now)
    {
        if (!_providerIntervals.TryGetValue(providerId, out var interval) || interval <= TimeSpan.Zero)
        {
            return true;
        }

        return !_lastRead.TryGetValue(providerId, out var last) || now - last >= interval;
    }

    private void AppendCachedReadings(string providerId, DateTimeOffset now, List<SensorReading> readings)
    {
        if (_providerReadings.TryGetValue(providerId, out var cached) && cached.Count > 0)
        {
            readings.AddRange(_normalizer.NormalizeMany(cached, now, _staleAfter));
        }
    }

    private void ReplaceProviderDevices(IHardwareProvider provider, IReadOnlyList<HardwareDevice> discovered)
    {
        var others = _devices
            .Where(device => !string.Equals(device.Provider, provider.ProviderId, StringComparison.OrdinalIgnoreCase))
            .ToList();
        others.AddRange(NormalizeDevices(provider, discovered));
        _devices = others;
    }

    private static List<HardwareDevice> NormalizeDevices(IHardwareProvider provider, IReadOnlyList<HardwareDevice> discovered)
    {
        var devices = new List<HardwareDevice>();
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

        return devices;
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
