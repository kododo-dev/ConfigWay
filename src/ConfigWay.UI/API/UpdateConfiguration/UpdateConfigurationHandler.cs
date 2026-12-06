using System.ComponentModel;
using System.Reflection;
using Kododo.ConfigWay.Core.Configuration;
using Kododo.ConfigWay.Core.Model;
using Kododo.Reiho.AspNetCore.API;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using CoreOptions = Kododo.ConfigWay.Core.Configuration.Options;

namespace Kododo.ConfigWay.UI.API.UpdateConfiguration;

internal class UpdateConfigurationHandler(
    Configuration configuration,
    IConfigurationEditor configurationEditor,
    IConfiguration appConfiguration,
    IServiceProvider services) : IRequestHandler<UpdateConfiguration>
{
    public async Task HandleAsync(
        UpdateConfiguration request,
        CancellationToken stoppingToken)
    {
        if (request.Settings?.Any(s => s is null) == true)
            throw new RequestException("The settings are not valid.")
            {
                Errors = new Dictionary<string, string[]> { ["settings"] = ["The list contains an empty entry."] },
            };

        var settings = request.Settings ?? [];
        var keysToDelete = request.KeysToDelete ?? [];
        var keys = new OptionKeys(configuration.Options);

        var keyErrors = CheckKeys(settings, keysToDelete, keys);
        if (keyErrors.Count > 0)
            throw new RequestException("The settings are not valid.") { Errors = keyErrors };

        // The messages name the setting or the options section they are about, so they are all reported for the
        // settings field rather than for single entries of it.
        var errors = Validate(settings, keysToDelete, keys);
        if (errors.Length > 0)
            throw new RequestException("The settings are not valid.")
            {
                Errors = new Dictionary<string, string[]> { ["settings"] = errors },
            };

        await configuration.Store.UpdateAsync(settings, keysToDelete, stoppingToken);

        // Once saved, the change must reach this instance even if the client has gone away.
        await configurationEditor.ReloadAllAsync(CancellationToken.None);
    }

    /// <summary>
    /// Only the keys of the registered options may be written or deleted. The store also holds the feature flags of
    /// ConfigWay.FeatureManagement, which have their own API and checks.
    /// </summary>
    private static Dictionary<string, string[]> CheckKeys(Setting[] settings, string[] keysToDelete, OptionKeys keys)
    {
        var errors = new Dictionary<string, string[]>();

        var settingErrors = settings
            .GroupBy(s => s.Key ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => $"{g.Key}: the setting is listed more than once.")
            .Concat(settings
                .Select(s => s.Key ?? string.Empty)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(k => !IsEditable(k, keys))
                .Select(k => $"{k}: not a setting of the registered options."))
            .ToArray();
        if (settingErrors.Length > 0)
            errors["settings"] = settingErrors;

        var deleteErrors = keysToDelete
            .Select(k => k ?? string.Empty)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(k => !IsEditable(k, keys))
            .Select(k => $"{k}: not a setting of the registered options.")
            .ToArray();
        if (deleteErrors.Length > 0)
            errors["keysToDelete"] = deleteErrors;

        return errors;
    }

    private static bool IsEditable(string key, OptionKeys keys) =>
        !key.Equals(FeatureManagementSection, StringComparison.OrdinalIgnoreCase) &&
        !key.StartsWith(FeatureManagementSection + ":", StringComparison.OrdinalIgnoreCase) &&
        keys.Contains(key);

    private const string FeatureManagementSection = "feature_management";

    private string[] Validate(Setting[] settings, string[] keysToDelete, OptionKeys keys)
    {
        var errors = new List<string>();

        foreach (var options in configuration.Options)
        {
            var prefix = options.Key + ":";
            var relevant =
                settings.Any(s => s.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) ||
                keysToDelete.Any(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
            if (!relevant)
                continue;

            var instance = Bind(options, settings, keysToDelete, keys, errors);
            if (instance is not null)
                RunValidators(options, instance, errors);
        }

        return [.. errors.Distinct()];
    }

    /// <summary>
    /// Binds the options the way <see cref="IOptionsMonitor{TOptions}"/> will after the save: the current
    /// configuration with the changes applied. A setting without a value hides the layers below ConfigWay, so the
    /// property keeps its default; a deleted key lets them apply again.
    /// </summary>
    /// <remarks>
    /// Every value is converted first, because the binder silently leaves out collection items it cannot convert.
    /// </remarks>
    private object? Bind(
        CoreOptions options,
        Setting[] settings,
        string[] keysToDelete,
        OptionKeys keys,
        List<string> errors)
    {
        var values = appConfiguration.GetSection(options.Key).AsEnumerable()
            .Where(p => p.Value is not null)
            .ToDictionary(p => p.Key, p => p.Value, StringComparer.OrdinalIgnoreCase);

        foreach (var key in keysToDelete)
            Revert(values, key);

        foreach (var setting in settings)
        {
            if (setting.Value is null)
                values.Remove(setting.Key);
            else
                values[setting.Key] = setting.Value;
        }

        var valid = true;
        foreach (var (key, value) in values)
        {
            if (!keys.TryGetType(key, out var type))
                continue;

            try
            {
                ConvertValue(value!, type);
            }
            catch (Exception ex)
            {
                errors.Add($"{key}: {ex.Message}");
                valid = false;
            }
        }

        if (!valid)
            return null;

        var section = new Microsoft.Extensions.Configuration.ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build()
            .GetSection(options.Key);
        var instance = Activator.CreateInstance(options.Type)!;
        try
        {
            section.Bind(instance);
            return instance;
        }
        catch (Exception ex)
        {
            errors.Add($"{options.Key}: {ex.Message}");
            return null;
        }
    }

    private void Revert(Dictionary<string, string?> values, string key)
    {
        var lower = ValueBelowConfigWay(key);
        if (lower is null)
            values.Remove(key);
        else
            values[key] = lower;
    }

    private string? ValueBelowConfigWay(string key)
    {
        if (appConfiguration is not IConfigurationRoot root)
            return null;

        foreach (var provider in root.Providers.Reverse())
        {
            if (provider is not StoreConfigurationProvider && provider.TryGet(key, out var value))
                return value;
        }

        return null;
    }

    private void RunValidators(CoreOptions options, object instance, List<string> errors)
    {
        var validatorType = typeof(IValidateOptions<>).MakeGenericType(options.Type);
        var method = validatorType.GetMethod(nameof(IValidateOptions<object>.Validate))!;

        foreach (var validator in services.GetServices(validatorType))
        {
            ValidateOptionsResult result;
            try
            {
                // The default name, as IOptions<T> asks for: ValidateDataAnnotations() and Validate(...) skip any other.
                result = (ValidateOptionsResult)method.Invoke(validator, [Microsoft.Extensions.Options.Options.DefaultName, instance])!;
            }
            catch (TargetInvocationException tie)
            {
                var inner = tie.InnerException ?? tie;
                errors.Add($"{options.Key}: validator '{validator?.GetType().Name}' threw {inner.GetType().Name}: {inner.Message}");
                continue;
            }
            catch (Exception ex)
            {
                errors.Add($"{options.Key}: validator '{validator?.GetType().Name}' threw {ex.GetType().Name}: {ex.Message}");
                continue;
            }

            if (result.Failed)
                errors.AddRange(result.Failures);
        }
    }

    private static void ConvertValue(string value, Type targetType)
    {
        var underlying = Nullable.GetUnderlyingType(targetType);
        if (underlying is not null && value.Length == 0)
            return;

        // The configuration binder converts with the type converter, so "1,5" is refused here as it would be there.
        TypeDescriptor.GetConverter(underlying ?? targetType).ConvertFromInvariantString(value);
    }
}
