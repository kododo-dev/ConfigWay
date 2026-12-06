using Kododo.ConfigWay.Core.Configuration;
using Kododo.ConfigWay.Core.Model;
using Kododo.ConfigWay.Core.Store;
using Kododo.ConfigWay.UI.API.UpdateConfiguration;
using Kododo.Reiho.AspNetCore.API;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;
using CoreOptions = Kododo.ConfigWay.Core.Configuration.Options;

namespace Kododo.ConfigWay.Tests.Unit;

public class UpdateConfigurationHandlerTests
{
    private readonly IStore _store = Substitute.For<IStore>();
    private readonly IConfigurationEditor _editor = Substitute.For<IConfigurationEditor>();
    private readonly Dictionary<string, string?> _appValues = new();
    private readonly List<Setting> _storeValues = [];
    private ServiceCollection _serviceCollection = new ServiceCollection();
    private ServiceProvider? _serviceProvider;

    public UpdateConfigurationHandlerTests()
    {
        BuildServiceProvider();
    }

    private static async Task<string[]> ErrorsOf(Task handling)
    {
        try
        {
            await handling;
            return [];
        }
        catch (RequestException e)
        {
            Assert.Equal(StatusCodes.Status400BadRequest, e.StatusCode);
            return Assert.Single(e.Errors!, x => x.Key == "settings").Value;
        }
    }

    [Fact]
    public async Task HandleAsync_ValidSettings_ReturnsEmptyErrors()
    {
        var handler = CreateHandler(new CoreOptions("Simple", typeof(SimpleOptions)));
        var settings = new[] { new Setting("Simple:Name", "Alice") };

        var errors = await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        Assert.Empty(errors);
    }

    [Fact]
    public async Task HandleAsync_ValidSettings_PersistsToStore()
    {
        var handler = CreateHandler(new CoreOptions("Simple", typeof(SimpleOptions)));
        var settings = new[] { new Setting("Simple:Name", "Alice") };

        await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        await _store.Received(1).UpdateAsync(
            Arg.Is<IReadOnlyCollection<Setting>>(s => s.Any(x => x.Key == "Simple:Name")),
            Arg.Any<IReadOnlyCollection<string>>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_ValidSettings_TriggersReload()
    {
        var handler = CreateHandler(new CoreOptions("Simple", typeof(SimpleOptions)));
        var settings = new[] { new Setting("Simple:Name", "Alice") };

        await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        await _editor.Received(1).ReloadAllAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_NullValue_Accepted()
    {
        var handler = CreateHandler(new CoreOptions("Simple", typeof(SimpleOptions)));
        var settings = new[] { new Setting("Simple:Name", null) };

        var errors = await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        Assert.Empty(errors);
    }

    [Fact]
    public async Task HandleAsync_WhenValidatorFails_ReturnsErrors()
    {
        RegisterValidator(new AlwaysFailValidator());
        var handler = CreateHandler(new CoreOptions("Simple", typeof(SimpleOptions)));
        var settings = new[] { new Setting("Simple:Name", "X") };

        var errors = await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        Assert.Single(errors, e => e == AlwaysFailValidator.ErrorMessage);
    }

    [Fact]
    public async Task HandleAsync_ValidateFromTheOptionsBuilder_ReturnsErrors()
    {
        _serviceCollection.AddOptions<SimpleOptions>().Validate(o => o.Name != "bad", "Name must not be bad.");
        BuildServiceProvider();
        var handler = CreateHandler(new CoreOptions("Simple", typeof(SimpleOptions)));
        var settings = new[] { new Setting("Simple:Name", "bad") };

        var errors = await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        Assert.Contains("Name must not be bad.", errors);
        await _store.DidNotReceive().UpdateAsync(Arg.Any<IReadOnlyCollection<Setting>>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_ValidateDataAnnotations_ReturnsErrors()
    {
        _serviceCollection.AddOptions<PortOptions>().ValidateDataAnnotations();
        BuildServiceProvider();
        var handler = CreateHandler(new CoreOptions("Smtp", typeof(PortOptions)));
        var settings = new[] { new Setting("Smtp:Port", "0") };

        var errors = await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        Assert.Contains(errors, e => e.Contains("The field Port must be between 1 and 65535"));
        await _store.DidNotReceive().UpdateAsync(Arg.Any<IReadOnlyCollection<Setting>>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_ValidateDataAnnotations_AcceptsAValidValue()
    {
        _serviceCollection.AddOptions<PortOptions>().ValidateDataAnnotations();
        BuildServiceProvider();
        var handler = CreateHandler(new CoreOptions("Smtp", typeof(PortOptions)));
        var settings = new[] { new Setting("Smtp:Port", "587") };

        var errors = await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        Assert.Empty(errors);
    }

    [Fact]
    public async Task HandleAsync_WhenValidatorFails_DoesNotPersistToStore()
    {
        RegisterValidator(new AlwaysFailValidator());
        var handler = CreateHandler(new CoreOptions("Simple", typeof(SimpleOptions)));
        var settings = new[] { new Setting("Simple:Name", "X") };

        await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        await _store.DidNotReceive().UpdateAsync(Arg.Any<IReadOnlyCollection<Setting>>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenValidatorFails_DoesNotTriggerReload()
    {
        RegisterValidator(new AlwaysFailValidator());
        var handler = CreateHandler(new CoreOptions("Simple", typeof(SimpleOptions)));
        var settings = new[] { new Setting("Simple:Name", "X") };

        await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        await _editor.DidNotReceive().ReloadAllAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_ConditionalValidator_FailsWhenNameEmpty()
    {
        RegisterValidator(new ConditionalValidator());
        var handler = CreateHandler(new CoreOptions("Simple", typeof(SimpleOptions)));
        var settings = new[] { new Setting("Simple:Name", "") };

        var errors = await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        Assert.Single(errors, e => e == ConditionalValidator.ErrorMessage);
    }

    [Fact]
    public async Task HandleAsync_ConditionalValidator_PassesWhenNameProvided()
    {
        RegisterValidator(new ConditionalValidator());
        var handler = CreateHandler(new CoreOptions("Simple", typeof(SimpleOptions)));
        var settings = new[] { new Setting("Simple:Name", "Alice") };

        var errors = await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        Assert.Empty(errors);
    }

    [Fact]
    public async Task HandleAsync_SettingsForDifferentSection_DoesNotRunValidator()
    {
        RegisterValidator(new AlwaysFailValidator());
        var handler = CreateHandler(
            new CoreOptions("Simple", typeof(SimpleOptions)),
            new CoreOptions("Other", typeof(ChildOptions)));

        var settings = new[] { new Setting("Other:ChildProp", "value") };

        var errors = await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("True")]
    [InlineData("False")]
    [InlineData("true")]
    [InlineData("false")]
    public async Task HandleAsync_BoolValue_Accepted(string value)
    {
        var handler = CreateHandler(new CoreOptions("T", typeof(TypedOptions)));
        var settings = new[] { new Setting("T:Enabled", value) };

        var errors = await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        Assert.Empty(errors);
    }

    [Fact]
    public async Task HandleAsync_InvalidBoolValue_ReturnsError()
    {
        var handler = CreateHandler(new CoreOptions("T", typeof(TypedOptions)));
        var settings = new[] { new Setting("T:Enabled", "yes") };

        var errors = await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        Assert.Single(errors, e => e.Contains("T:Enabled"));
    }

    [Fact]
    public async Task HandleAsync_IntValue_Accepted()
    {
        var handler = CreateHandler(new CoreOptions("T", typeof(TypedOptions)));
        var settings = new[] { new Setting("T:Count", "42") };

        var errors = await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        Assert.Empty(errors);
    }

    [Fact]
    public async Task HandleAsync_InvalidIntValue_ReturnsError()
    {
        var handler = CreateHandler(new CoreOptions("T", typeof(TypedOptions)));
        var settings = new[] { new Setting("T:Count", "not-a-number") };

        var errors = await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        Assert.Single(errors, e => e.Contains("T:Count"));
    }

    [Theory]
    [InlineData("Low")]
    [InlineData("Medium")]
    [InlineData("High")]
    [InlineData("low")]
    [InlineData("HIGH")]
    public async Task HandleAsync_EnumValue_Accepted(string value)
    {
        var handler = CreateHandler(new CoreOptions("T", typeof(TypedOptions)));
        var settings = new[] { new Setting("T:Level", value) };

        var errors = await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        Assert.Empty(errors);
    }

    [Fact]
    public async Task HandleAsync_InvalidEnumValue_ReturnsError()
    {
        var handler = CreateHandler(new CoreOptions("T", typeof(TypedOptions)));
        var settings = new[] { new Setting("T:Level", "Critical") };

        var errors = await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        Assert.Single(errors, e => e.Contains("T:Level"));
    }

    [Fact]
    public async Task HandleAsync_NestedProperty_ValidatesCorrectly()
    {
        var handler = CreateHandler(new CoreOptions("Root", typeof(NestedOptions)));
        var settings = new[] { new Setting("Root:Child:ChildProp", "value") };

        var errors = await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        Assert.Empty(errors);
    }

    [Fact]
    public async Task HandleAsync_UnknownProperty_ReturnsError()
    {
        var handler = CreateHandler(new CoreOptions("Simple", typeof(SimpleOptions)));
        var settings = new[] { new Setting("Simple:DoesNotExist", "value") };

        var errors = await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        Assert.Single(errors, e => e.Contains("Simple:DoesNotExist"));
    }

    [Fact]
    public async Task HandleAsync_SimpleArrayItemKey_AcceptedWithoutError()
    {
        var handler = CreateHandler(new CoreOptions("A", typeof(SimpleArrayOptions)));
        var settings = new[] { new Setting("A:Tags:0", "production") };

        var errors = await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        Assert.Empty(errors);
    }

    [Fact]
    public async Task HandleAsync_SimpleArrayItemKey_PersistedToStore()
    {
        var handler = CreateHandler(new CoreOptions("A", typeof(SimpleArrayOptions)));
        var settings = new[] { new Setting("A:Tags:0", "production") };

        await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        await _store.Received(1).UpdateAsync(
            Arg.Is<IReadOnlyCollection<Setting>>(s => s.Any(x => x.Key == "A:Tags:0")),
            Arg.Any<IReadOnlyCollection<string>>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_ComplexArrayItemFieldKey_AcceptedWithoutError()
    {
        var handler = CreateHandler(new CoreOptions("C", typeof(ComplexArrayOptions)));
        var settings = new[] { new Setting("C:Items:0:Name", "First item") };

        var errors = await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        Assert.Empty(errors);
    }

    [Fact]
    public async Task HandleAsync_MultipleArrayItems_AllAccepted()
    {
        var handler = CreateHandler(new CoreOptions("A", typeof(SimpleArrayOptions)));
        var settings = new[]
        {
            new Setting("A:Tags:0", "alpha"),
            new Setting("A:Tags:1", "beta"),
            new Setting("A:Tags:2", "gamma"),
        };

        var errors = await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        Assert.Empty(errors);
    }

    [Fact]
    public async Task HandleAsync_WithKeysToDelete_CallsDeleteOnStore()
    {
        var handler = CreateHandler(new CoreOptions("A", typeof(SimpleArrayOptions)));
        var request = new UpdateConfiguration([])
        {
            KeysToDelete = ["A:Tags:0", "A:Tags:1"],
        };

        await ErrorsOf(handler.HandleAsync(request, default));

        await _store.Received(1).UpdateAsync(
            Arg.Any<IReadOnlyCollection<Setting>>(),
            Arg.Is<IReadOnlyCollection<string>>(k =>
                k.Contains("A:Tags:0") && k.Contains("A:Tags:1")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WithKeysToDelete_TriggersReload()
    {
        var handler = CreateHandler(new CoreOptions("A", typeof(SimpleArrayOptions)));
        var request = new UpdateConfiguration([]) { KeysToDelete = ["A:Tags:0"] };

        await ErrorsOf(handler.HandleAsync(request, default));

        await _editor.Received(1).ReloadAllAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_EmptyKeysToDelete_DoesNotCallDelete()
    {
        var handler = CreateHandler(new CoreOptions("Simple", typeof(SimpleOptions)));
        var settings = new[] { new Setting("Simple:Name", "Alice") };

        await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        await _store.Received(1).UpdateAsync(
            Arg.Any<IReadOnlyCollection<Setting>>(),
            Arg.Is<IReadOnlyCollection<string>>(k => k.Count == 0),
            Arg.Any<CancellationToken>());
        await _store.DidNotReceive().DeleteAsync(
            Arg.Any<IReadOnlyCollection<string>>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_SettingsAndKeysToDelete_SavedInOneUpdate()
    {
        var handler = CreateHandler(new CoreOptions("A", typeof(SimpleArrayOptions)));
        var request = new UpdateConfiguration([new Setting("A:Tags:0", "a")]) { KeysToDelete = ["A:Tags:1"] };

        await ErrorsOf(handler.HandleAsync(request, default));

        await _store.Received(1).UpdateAsync(
            Arg.Is<IReadOnlyCollection<Setting>>(s => s.Single().Key == "A:Tags:0"),
            Arg.Is<IReadOnlyCollection<string>>(k => k.Single() == "A:Tags:1"),
            Arg.Any<CancellationToken>());
        await _store.DidNotReceive().SetAsync(Arg.Any<IReadOnlyCollection<Setting>>(), Arg.Any<CancellationToken>());
        await _store.DidNotReceive().DeleteAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_RequestCancelledAfterTheSave_StillReloads()
    {
        using var request = new CancellationTokenSource();
        _store.UpdateAsync(
                Arg.Any<IReadOnlyCollection<Setting>>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                request.Cancel();
                return Task.CompletedTask;
            });
        var handler = CreateHandler(new CoreOptions("Simple", typeof(SimpleOptions)));

        await handler.HandleAsync(new UpdateConfiguration([new Setting("Simple:Name", "Alice")]), request.Token);

        await _editor.Received(1).ReloadAllAsync(Arg.Is<CancellationToken>(t => !t.CanBeCanceled));
    }

    [Theory]
    [InlineData("T:Count", "1,5")]
    [InlineData("F:Ratio", "1,5")]
    [InlineData("F:Price", "1,5")]
    [InlineData("F:Ratio", "1.5.1")]
    public async Task HandleAsync_NumberTheBinderCannotRead_ReturnsError(string key, string value)
    {
        var handler = CreateHandler(
            new CoreOptions("T", typeof(TypedOptions)),
            new CoreOptions("F", typeof(FractionOptions)));
        var settings = new[] { new Setting(key, value) };

        var errors = await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        Assert.Single(errors, e => e.Contains(key));
        await _store.DidNotReceive().UpdateAsync(Arg.Any<IReadOnlyCollection<Setting>>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("1.5")]
    [InlineData("-0.25")]
    [InlineData("1e3")]
    public async Task HandleAsync_NumberWithDot_Accepted(string value)
    {
        var handler = CreateHandler(new CoreOptions("F", typeof(FractionOptions)));
        var settings = new[] { new Setting("F:Ratio", value), new Setting("F:Price", "19.99") };

        var errors = await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("Other:Key")]
    [InlineData("Simple")]
    [InlineData("SimpleX:Name")]
    [InlineData("feature_management:flags/Beta")]
    [InlineData("FEATURE_MANAGEMENT:feature_flags:0:id")]
    public async Task HandleAsync_KeyOutsideTheOptions_IsRefused(string key)
    {
        var handler = CreateHandler(new CoreOptions("Simple", typeof(SimpleOptions)));
        var settings = new[] { new Setting("Simple:Name", "Alice"), new Setting(key, "value") };

        var errors = await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        Assert.Single(errors, e => e.StartsWith(key + ":"));
        await _store.DidNotReceive().UpdateAsync(Arg.Any<IReadOnlyCollection<Setting>>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_FeatureManagementKeys_RefusedEvenWhenRegisteredAsOptions()
    {
        var handler = CreateHandler(new CoreOptions("feature_management", typeof(SimpleOptions)));
        var settings = new[] { new Setting("feature_management:Name", "x") };

        var errors = await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        Assert.Single(errors, e => e.StartsWith("feature_management:Name:"));
    }

    [Theory]
    [InlineData("feature_management:flags/Beta")]
    [InlineData("Other:Key")]
    public async Task HandleAsync_KeyToDeleteOutsideTheOptions_IsRefused(string key)
    {
        var handler = CreateHandler(new CoreOptions("A", typeof(SimpleArrayOptions)));
        var request = new UpdateConfiguration([]) { KeysToDelete = ["A:Tags:0", key] };

        var problem = await Assert.ThrowsAsync<RequestException>(() => handler.HandleAsync(request, default));

        Assert.Equal(StatusCodes.Status400BadRequest, problem.StatusCode);
        Assert.Single(Assert.Single(problem.Errors!, x => x.Key == "keysToDelete").Value, e => e.StartsWith(key + ":"));
        await _store.DidNotReceive().UpdateAsync(Arg.Any<IReadOnlyCollection<Setting>>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("Simple:Name", "Simple:Name")]
    [InlineData("Simple:Name", "simple:NAME")]
    public async Task HandleAsync_DuplicateKeys_ReturnsValidationProblem(string first, string second)
    {
        var handler = CreateHandler(new CoreOptions("Simple", typeof(SimpleOptions)));
        var settings = new[] { new Setting(first, "a"), new Setting(second, "b") };

        var errors = await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        Assert.Single(errors, e => e.Contains("more than once"));
        await _store.DidNotReceive().UpdateAsync(Arg.Any<IReadOnlyCollection<Setting>>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("A:Ports:0", "abc")]
    [InlineData("A:Ports:3", "1.5")]
    [InlineData("C:Items:0:Priority", "high")]
    [InlineData("C:Items:2:Category", "Tertiary")]
    public async Task HandleAsync_ArrayItemOfWrongType_ReturnsError(string key, string value)
    {
        var handler = CreateHandler(
            new CoreOptions("A", typeof(SimpleArrayOptions)),
            new CoreOptions("C", typeof(ComplexArrayOptions)));
        var settings = new[] { new Setting(key, value) };

        var errors = await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        Assert.Single(errors, e => e.StartsWith(key + ":"));
        await _store.DidNotReceive().UpdateAsync(Arg.Any<IReadOnlyCollection<Setting>>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("A:Tags")]
    [InlineData("A:Tags:first")]
    [InlineData("A:Tags:-1")]
    [InlineData("A:Tags:0:Name")]
    [InlineData("C:Items:0")]
    [InlineData("C:Items:0:DoesNotExist")]
    [InlineData("C:Items:x:Name")]
    public async Task HandleAsync_KeyThatIsNotAnArrayItem_IsRefused(string key)
    {
        var handler = CreateHandler(
            new CoreOptions("A", typeof(SimpleArrayOptions)),
            new CoreOptions("C", typeof(ComplexArrayOptions)));
        var settings = new[] { new Setting(key, "1") };

        var errors = await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        Assert.Single(errors, e => e.StartsWith(key + ": not a setting"));
    }

    [Fact]
    public async Task HandleAsync_Validator_SeesArrayItemsFromConfigurationAndRequest()
    {
        _appValues["A:Ports:0"] = "80";
        _storeValues.Add(new Setting("A:Ports:1", "443"));
        _storeValues.Add(new Setting("A:Ports:2", "9000"));
        var validator = new CapturingValidator<SimpleArrayOptions>();
        RegisterValidator(validator);
        var handler = CreateHandler(new CoreOptions("A", typeof(SimpleArrayOptions)));
        var request = new UpdateConfiguration([new Setting("A:Ports:3", "8080")]) { KeysToDelete = ["A:Ports:2"] };

        var errors = await ErrorsOf(handler.HandleAsync(request, default));

        Assert.Empty(errors);
        Assert.Equal([80, 443, 8080], validator.Seen!.Ports);
    }

    [Fact]
    public async Task HandleAsync_ClearedValue_ValidatedWithTheClassDefault()
    {
        _appValues["T:Count"] = "3";
        _storeValues.Add(new Setting("T:Count", "5"));
        var validator = new CapturingValidator<TypedOptions>();
        RegisterValidator(validator);
        var handler = CreateHandler(new CoreOptions("T", typeof(TypedOptions)));
        var settings = new[] { new Setting("T:Count", null) };

        var errors = await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        Assert.Empty(errors);
        Assert.Equal(0, validator.Seen!.Count);
    }

    [Fact]
    public async Task HandleAsync_DeletedKey_ValidatedWithTheValueBelowConfigWay()
    {
        _appValues["T:Count"] = "3";
        _storeValues.Add(new Setting("T:Count", "5"));
        var validator = new CapturingValidator<TypedOptions>();
        RegisterValidator(validator);
        var handler = CreateHandler(new CoreOptions("T", typeof(TypedOptions)));
        var request = new UpdateConfiguration([]) { KeysToDelete = ["T:Count"] };

        var errors = await ErrorsOf(handler.HandleAsync(request, default));

        Assert.Empty(errors);
        Assert.Equal(3, validator.Seen!.Count);
    }

    [Fact]
    public async Task HandleAsync_InvalidValueAlreadyInConfiguration_ReturnsError()
    {
        _appValues["A:Ports:0"] = "abc";
        var handler = CreateHandler(new CoreOptions("A", typeof(SimpleArrayOptions)));
        var settings = new[] { new Setting("A:Tags:0", "production") };

        var errors = await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        Assert.Single(errors, e => e.Contains("A:Ports:0"));
    }

    [Fact]
    public async Task HandleAsync_NullEntryInSettings_ReturnsValidationProblem()
    {
        var handler = CreateHandler(new CoreOptions("Simple", typeof(SimpleOptions)));
        var request = new UpdateConfiguration([null!]);

        var errors = await ErrorsOf(handler.HandleAsync(request, default));

        Assert.Single(errors);
        await _store.DidNotReceive().UpdateAsync(Arg.Any<IReadOnlyCollection<Setting>>(), Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_EmptyValueForNullableNumber_Accepted()
    {
        var handler = CreateHandler(new CoreOptions("T", typeof(TypedOptions)));
        var settings = new[] { new Setting("T:Optional", "") };

        var errors = await ErrorsOf(handler.HandleAsync(new UpdateConfiguration(settings), default));

        Assert.Empty(errors);
    }

    public sealed class PortOptions
    {
        [System.ComponentModel.DataAnnotations.Range(1, 65535)]
        public int Port { get; set; } = 25;
    }

    private sealed class CapturingValidator<T> : IValidateOptions<T> where T : class
    {
        public T? Seen { get; private set; }

        public ValidateOptionsResult Validate(string? name, T options)
        {
            Seen = options;
            return ValidateOptionsResult.Success;
        }
    }

    private sealed class StoreProvider : StoreConfigurationProvider
    {
        protected override IEnumerable<KeyValuePair<string, string?>> Select(IReadOnlyList<Setting> settings) =>
            settings.Select(s => new KeyValuePair<string, string?>(s.Key, s.Value));
    }

    private UpdateConfigurationHandler CreateHandler(params CoreOptions[] options)
    {
        var config = new Configuration(_store, options);
        var storeProvider = new StoreProvider();
        storeProvider.Apply(_storeValues);
        var appConfig = new ConfigurationRoot([
            new MemoryConfigurationProvider(new MemoryConfigurationSource { InitialData = _appValues }),
            storeProvider,
        ]);
        return new UpdateConfigurationHandler(config, _editor, appConfig, _serviceProvider!);
    }

    private void RegisterValidator<T>(IValidateOptions<T> validator) where T : class
    {
        _serviceCollection.AddSingleton(validator);
        BuildServiceProvider();
    }

    private void BuildServiceProvider()
    {
        _serviceProvider = _serviceCollection.BuildServiceProvider();
    }
}
