using Kododo.ConfigWay.Core.Model;
using Kododo.ConfigWay.Core.Store;

namespace Kododo.ConfigWay;

internal sealed class InMemoryStore : IStore
{
    // One lock for reads and writes, so that an update is seen whole or not at all.
    private readonly Lock _lock = new();
    private readonly Dictionary<string, Setting> _settings = new(StringComparer.OrdinalIgnoreCase);

    public Task InitializeAsync(CancellationToken stoppingToken = default)
    {
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Setting>> GetAllAsync(CancellationToken stoppingToken = default)
    {
        lock (_lock)
            return Task.FromResult<IReadOnlyList<Setting>>(_settings.Values.ToList());
    }

    public Task SetAsync(IReadOnlyCollection<Setting> settings, CancellationToken stoppingToken = default) =>
        UpdateAsync(settings, [], stoppingToken);

    public Task DeleteAsync(IReadOnlyCollection<string> keys, CancellationToken stoppingToken = default) =>
        UpdateAsync([], keys, stoppingToken);

    public Task UpdateAsync(
        IReadOnlyCollection<Setting> settings,
        IReadOnlyCollection<string> keysToDelete,
        CancellationToken stoppingToken = default)
    {
        lock (_lock)
        {
            foreach (var key in keysToDelete)
                _settings.Remove(key);

            foreach (var setting in settings)
                _settings[setting.Key] = setting;
        }

        return Task.CompletedTask;
    }
}