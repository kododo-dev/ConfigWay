using Kododo.ConfigWay.Core.Model;

namespace Kododo.ConfigWay.Core.Store;

/// <summary>
/// Defines the persistence contract for ConfigWay overrides.
/// Implement this interface to use a custom storage backend (e.g. a database, a file, Redis).
/// </summary>
public interface IStore
{
    /// <summary>
    /// Called once at startup before the configuration provider is registered.
    /// Use this to run schema migrations, warm up connections, or perform any
    /// one-time initialisation required by the store.
    /// </summary>
    Task InitializeAsync(CancellationToken stoppingToken = default);

    /// <summary>
    /// Returns all settings currently persisted in the store.
    /// ConfigWay filters the returned collection to keys that belong to registered option types.
    /// </summary>
    Task<IReadOnlyList<Setting>> GetAllAsync(CancellationToken stoppingToken = default);

    /// <summary>
    /// Persists the provided settings. Existing entries for the same keys are overwritten.
    /// A <see cref="Setting"/> with a <see langword="null"/> <see cref="Setting.Value"/>
    /// stores an explicit <see langword="null"/> override.
    /// </summary>
    Task SetAsync(IReadOnlyCollection<Setting> settings, CancellationToken stoppingToken = default);

    /// <summary>
    /// Removes the settings with the specified keys, effectively restoring those
    /// configuration values to whatever the base configuration provides.
    /// Non-existent keys are silently ignored.
    /// </summary>
    Task DeleteAsync(IReadOnlyCollection<string> keys, CancellationToken stoppingToken = default);

    /// <summary>
    /// Removes the settings with the keys in <paramref name="keysToDelete"/>, then persists
    /// <paramref name="settings"/>, as one change: either both are kept or neither is.
    /// A key in both lists ends up with the value from <paramref name="settings"/>.
    /// </summary>
    /// <remarks>
    /// The default implementation calls <see cref="DeleteAsync"/> and then <see cref="SetAsync"/>, which is not
    /// atomic; stores that can do better (e.g. in a database transaction) should override it.
    /// </remarks>
    async Task UpdateAsync(
        IReadOnlyCollection<Setting> settings,
        IReadOnlyCollection<string> keysToDelete,
        CancellationToken stoppingToken = default)
    {
        if (keysToDelete.Count > 0)
            await DeleteAsync(keysToDelete, stoppingToken);
        if (settings.Count > 0)
            await SetAsync(settings, stoppingToken);
    }
}
