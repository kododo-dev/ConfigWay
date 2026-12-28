using Kododo.ConfigWay.Core.Configuration;
using Kododo.ConfigWay.Core.Model;

namespace Kododo.ConfigWay;

/// <summary>
/// Exposes a method to trigger a live reload of all ConfigWay-managed configuration values.
/// This is typically used by the UI editor after saving changes, so that the running
/// application picks them up immediately without a restart.
/// </summary>
/// <remarks>
/// The implementation is registered as a singleton in the DI container by
/// <see cref="HostApplicationBuilderExtensions.AddConfigWay"/>.
/// Consumers who need to trigger a reload programmatically can resolve this interface
/// from the service provider.
/// </remarks>
public interface IConfigurationEditor
{
    /// <summary>
    /// Reloads all ConfigWay overrides from the store, including the providers added by extension packages,
    /// and notifies <see cref="Microsoft.Extensions.Options.IOptionsMonitor{TOptions}"/> subscribers.
    /// </summary>
    Task ReloadAllAsync(CancellationToken stoppingToken);
}

internal sealed class ConfigurationProvider(
    Configuration configuration,
    IReadOnlyList<StoreConfigurationProvider>? extensions = null,
    bool allowStartWithoutStore = false)
    : StoreConfigurationProvider, IConfigurationEditor
{
    private readonly OptionKeys _keys = new(configuration.Options);
    private readonly IReadOnlyList<StoreConfigurationProvider> _extensions = extensions ?? [];
    private readonly SemaphoreSlim _reloadLock = new(1, 1);
    private Dictionary<string, string?> _loaded = new(StringComparer.Ordinal);
    // False only when the initialization failed at startup; the store is then initialized before it is next read.
    private volatile bool _initialized = true;
    private volatile bool _storeLoaded;

    /// <summary>
    /// Why the store could not be initialized or read at startup, when
    /// <see cref="ConfigurationBuilder.AllowStartWithoutStore"/> let the application start without it.
    /// </summary>
    internal Exception? StartupError { get; private set; }

    /// <summary>Whether the overrides have been read from the store at least once.</summary>
    internal bool IsStoreLoaded => _storeLoaded;

    /// <summary>Initializes the store; called once at startup, before the provider is added to the configuration.</summary>
    internal void Initialize()
    {
        try
        {
            configuration.Store.InitializeAsync().GetAwaiter().GetResult();
        }
        catch (Exception ex) when (allowStartWithoutStore)
        {
            _initialized = false;
            StartupError = ex;
        }
    }

    public override void Load()
    {
        // Once the store has failed at startup, trying again here would hold up the start for every load;
        // the ReloadService tries again in the background.
        if (StartupError is not null && !_storeLoaded)
        {
            Apply([], notify: false);
            return;
        }

        try
        {
            var settings = configuration.Store.GetAllAsync().GetAwaiter().GetResult();
            Apply(settings, notify: false);
            _storeLoaded = true;
        }
        catch (Exception ex) when (allowStartWithoutStore && !_storeLoaded)
        {
            StartupError = ex;
            Apply([], notify: false);
        }
    }

    async Task IConfigurationEditor.ReloadAllAsync(CancellationToken stoppingToken)
    {
        await _reloadLock.WaitAsync(stoppingToken);
        try
        {
            var settings = await ReadStoreAsync(stoppingToken);
            Apply(settings, notify: true);
        }
        finally
        {
            _reloadLock.Release();
        }
    }

    /// <summary>
    /// Reads the store and reloads the providers only when a setting was added, changed or removed since the last
    /// load, e.g. by another instance of the application.
    /// </summary>
    /// <returns><c>true</c> when the values changed and the providers were reloaded.</returns>
    internal async Task<bool> ReloadIfChangedAsync(CancellationToken stoppingToken)
    {
        await _reloadLock.WaitAsync(stoppingToken);
        try
        {
            var wasLoaded = _storeLoaded;
            var settings = await ReadStoreAsync(stoppingToken);
            if (wasLoaded && !HasChanged(settings))
                return false;

            Apply(settings, notify: true);
            return true;
        }
        finally
        {
            _reloadLock.Release();
        }
    }

    /// <summary>Reads the store, initializing it first when that failed at startup.</summary>
    private async Task<IReadOnlyList<Setting>> ReadStoreAsync(CancellationToken stoppingToken)
    {
        if (!_initialized)
        {
            await configuration.Store.InitializeAsync(stoppingToken);
            _initialized = true;
        }

        return await configuration.Store.GetAllAsync(stoppingToken);
    }

    protected override IEnumerable<KeyValuePair<string, string?>> Select(IReadOnlyList<Setting> settings) =>
        settings
            .Where(s => _keys.Contains(s.Key))
            .Select(s => new KeyValuePair<string, string?>(s.Key, s.Value));

    private void Apply(IReadOnlyList<Setting> settings, bool notify)
    {
        // A custom selector can throw. Stage all providers before publishing any changes.
        var snapshot = Snapshot(settings);
        var data = Prepare(settings);
        var updates = _extensions.Select(p => (Provider: p, Data: p.Prepare(settings))).ToArray();
        Publish(data);
        foreach (var update in updates)
            update.Provider.Publish(update.Data);
        _loaded = snapshot;
        if (notify) _storeLoaded = true;

        if (!notify)
            return;

        NotifyReload();
        foreach (var extension in _extensions)
            extension.NotifyReload();
    }

    private bool HasChanged(IReadOnlyList<Setting> settings)
    {
        var current = Snapshot(settings);
        return current.Count != _loaded.Count ||
               current.Any(s => !_loaded.TryGetValue(s.Key, out var value) || value != s.Value);
    }

    private static Dictionary<string, string?> Snapshot(IReadOnlyList<Setting> settings)
    {
        var snapshot = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var setting in settings)
            snapshot[setting.Key] = setting.Value;
        return snapshot;
    }
}
