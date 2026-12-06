using Kododo.ConfigWay.Core.Model;
using Xunit;

namespace Kododo.ConfigWay.Tests.Unit;

public class InMemoryStoreTests
{
    private readonly InMemoryStore _store = new();

    public InMemoryStoreTests() =>
        _store.InitializeAsync().GetAwaiter().GetResult();

    [Fact]
    public async Task GetAll_WhenEmpty_ReturnsEmptyList()
    {
        var result = await _store.GetAllAsync();
        Assert.Empty(result);
    }

    [Fact]
    public async Task GetAll_AfterSet_ReturnsStoredSettings()
    {
        await _store.SetAsync([new Setting("Key1", "Value1"), new Setting("Key2", "Value2")]);

        var result = await _store.GetAllAsync();

        Assert.Equal(2, result.Count);
        Assert.Contains(result, s => s.Key == "Key1" && s.Value == "Value1");
        Assert.Contains(result, s => s.Key == "Key2" && s.Value == "Value2");
    }

    [Fact]
    public async Task Set_ExistingKey_OverwritesValue()
    {
        await _store.SetAsync([new Setting("Key", "OldValue")]);
        await _store.SetAsync([new Setting("Key", "NewValue")]);

        var result = await _store.GetAllAsync();

        Assert.Single(result);
        Assert.Equal("NewValue", result.Single().Value);
    }

    [Fact]
    public async Task Set_ExistingKey_DoesNotDuplicateRow()
    {
        await _store.SetAsync([new Setting("Key", "A")]);
        await _store.SetAsync([new Setting("Key", "B")]);
        await _store.SetAsync([new Setting("Key", "C")]);

        var result = await _store.GetAllAsync();
        Assert.Single(result, s => s.Key == "Key");
    }

    [Fact]
    public async Task Set_NullValue_StoredAndRetrievedAsNull()
    {
        await _store.SetAsync([new Setting("Key", null)]);

        var result = await _store.GetAllAsync();
        Assert.Null(result.Single(s => s.Key == "Key").Value);
    }

    [Fact]
    public async Task Set_NullThenNonNull_Overwrites()
    {
        await _store.SetAsync([new Setting("Key", null)]);
        await _store.SetAsync([new Setting("Key", "Value")]);

        var result = await _store.GetAllAsync();
        Assert.Equal("Value", result.Single(s => s.Key == "Key").Value);
    }

    [Fact]
    public async Task Set_MultipleSettings_AllInserted()
    {
        var settings = Enumerable.Range(1, 5)
            .Select(i => new Setting($"Key{i}", $"Value{i}"))
            .ToArray();

        await _store.SetAsync(settings);

        var result = await _store.GetAllAsync();
        Assert.Equal(5, result.Count);
    }

    [Fact]
    public async Task Update_DeletesThenSets()
    {
        await _store.SetAsync([new Setting("A", "1"), new Setting("B", "2")]);

        await _store.UpdateAsync([new Setting("B", "3"), new Setting("C", "4")], ["A", "B"]);

        var result = await _store.GetAllAsync();
        Assert.Equal(["B=3", "C=4"], result.Select(x => $"{x.Key}={x.Value}").Order());
    }
}
