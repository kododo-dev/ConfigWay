using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Kododo.ConfigWay;

/// <summary>
/// Checks the store every <see cref="ConfigurationBuilder.ReloadInterval"/> and reloads the configuration when
/// another instance of the application changed it. When the application started without the store
/// (<see cref="ConfigurationBuilder.AllowStartWithoutStore"/>), it also loads the overrides once the store answers.
/// </summary>
/// <param name="untilLoaded">Stop once the overrides have been loaded from the store.</param>
internal sealed class ReloadService(
    ConfigurationProvider configurationProvider,
    TimeSpan interval,
    ILogger<ReloadService> logger,
    bool untilLoaded = false) : BackgroundService
{
    /// <summary>How often the store is tried again after a failed start when no reload interval is set.</summary>
    internal static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (configurationProvider.StartupError is { } error && !configurationProvider.IsStoreLoaded)
            logger.LogWarning(error,
                "ConfigWay could not reach the store at startup; the application runs without the ConfigWay overrides until it can.");

        if (untilLoaded && configurationProvider.IsStoreLoaded)
            return;

        using var timer = new PeriodicTimer(interval);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    var wasLoaded = configurationProvider.IsStoreLoaded;
                    var changed = await configurationProvider.ReloadIfChangedAsync(stoppingToken);
                    if (!wasLoaded)
                        logger.LogInformation("ConfigWay reached the store; the overrides were loaded.");
                    else if (changed)
                        logger.LogInformation("ConfigWay settings changed in the store; the configuration was reloaded.");

                    if (untilLoaded)
                        return;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // The store may be unavailable for a while; the current values stay and the next tick tries again.
                    logger.LogWarning(ex, "ConfigWay could not check the store for changes.");
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }
}
