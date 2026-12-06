using Kododo.ConfigWay.Core.Configuration;
using Kododo.ConfigWay.Core.Model;
using Kododo.ConfigWay.Core.Store;
using Kododo.ConfigWay.FeatureManagement.API.ResetFeatureFlag;
using Kododo.ConfigWay.FeatureManagement.API.SaveFeatureFlag;
using Kododo.ConfigWay.FeatureManagement.Model;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Kododo.ConfigWay.FeatureManagement.Tests.Unit;

/// <summary>A saved change reaches the instance even when the request is cancelled right after the save.</summary>
public class ReloadAfterSaveTests
{
    private readonly CancellationTokenSource _request = new();
    private readonly CancellingStore _store;
    private readonly RecordingEditor _editor = new();
    private readonly Configuration _configuration;
    private readonly FlagCatalog _catalog;

    public ReloadAfterSaveTests()
    {
        _store = new CancellingStore(_request);
        _configuration = new Configuration(_store, []);
        _catalog = new FlagCatalog(new ConfigurationRoot([]), _configuration);
    }

    [Fact]
    public async Task SaveFeatureFlag_ReloadsWithoutTheRequestToken()
    {
        var handler = new SaveFeatureFlagHandler(
            _catalog, new RegisteredFilters(new ServiceCollection().BuildServiceProvider()), _configuration, _editor);

        await handler.HandleAsync(
            new SaveFeatureFlag(new FeatureFlag("Beta", true, RequirementType.Any, []), IsNew: true), _request.Token);

        Assert.True(_request.IsCancellationRequested);
        Assert.False(Assert.Single(_editor.Tokens).CanBeCanceled);
    }

    [Fact]
    public async Task ResetFeatureFlag_ReloadsWithoutTheRequestToken()
    {
        _store.Settings.Add(new Setting(StoredFlags.KeyFor("Beta"), """{ "enabled": true }"""));
        var handler = new ResetFeatureFlagHandler(_catalog, _configuration, _editor);

        await handler.HandleAsync(new ResetFeatureFlag("Beta"), _request.Token);

        Assert.True(_request.IsCancellationRequested);
        Assert.False(Assert.Single(_editor.Tokens).CanBeCanceled);
    }

    private sealed class RecordingEditor : IConfigurationEditor
    {
        public List<CancellationToken> Tokens { get; } = [];

        public Task ReloadAllAsync(CancellationToken stoppingToken)
        {
            Tokens.Add(stoppingToken);
            return Task.CompletedTask;
        }
    }

    /// <summary>Cancels the request once a change is saved, as when the client goes away at that moment.</summary>
    private sealed class CancellingStore(CancellationTokenSource request) : IStore
    {
        public List<Setting> Settings { get; } = [];

        public Task InitializeAsync(CancellationToken stoppingToken = default) => Task.CompletedTask;

        public Task<IReadOnlyList<Setting>> GetAllAsync(CancellationToken stoppingToken = default) =>
            Task.FromResult<IReadOnlyList<Setting>>(Settings.ToList());

        public Task SetAsync(IReadOnlyCollection<Setting> settings, CancellationToken stoppingToken = default)
        {
            Settings.AddRange(settings);
            request.Cancel();
            return Task.CompletedTask;
        }

        public Task DeleteAsync(IReadOnlyCollection<string> keys, CancellationToken stoppingToken = default)
        {
            Settings.RemoveAll(s => keys.Contains(s.Key));
            request.Cancel();
            return Task.CompletedTask;
        }
    }
}
