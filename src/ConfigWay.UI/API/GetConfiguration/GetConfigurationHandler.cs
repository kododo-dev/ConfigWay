using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;
using Kododo.ConfigWay.Core.Configuration;
using Kododo.ConfigWay.UI.DTO;
using Kododo.Reiho.AspNetCore.API;
using Microsoft.Extensions.Configuration;
using static Kododo.ConfigWay.TypeHelpers;

namespace Kododo.ConfigWay.UI.API.GetConfiguration;

internal sealed class GetConfigurationHandler(Configuration configuration, IConfiguration appConfiguration)
    : IRequestHandler<GetConfiguration, Section[]>
{
    private const string Mask = "***";

    // The configuration below ConfigWay is read from the application's providers as they are. A new
    // ConfigurationRoot over them would load every provider again and subscribe to their change tokens on each request.
    private readonly IConfigurationProvider[] _baseProviders = BaseProviders(appConfiguration);

    private static IConfigurationProvider[] BaseProviders(IConfiguration cfg)
    {
        var root = cfg as IConfigurationRoot
            ?? throw new InvalidOperationException(
                $"{nameof(GetConfigurationHandler)} requires IConfiguration to implement IConfigurationRoot.");
        return root.Providers.Where(p => p is not StoreConfigurationProvider).ToArray();
    }

    public Task<Section[]> HandleAsync(GetConfiguration request, CancellationToken cancellationToken)
    {
        var sections = configuration.Options
            .Select(o =>
            {
                var typeDisplay = o.Type.GetCustomAttribute<DisplayAttribute>();
                return BuildSection(
                    localKey:    o.Key,
                    fullKey:     o.Key,
                    type:        o.Type,
                    defaults:    TryCreate(o.Type),
                    displayName: typeDisplay?.GetName() ?? o.Key,
                    description: typeDisplay?.GetDescription(),
                    path:        new Path());
            })
            .ToArray();
        return Task.FromResult(sections);
    }

    private Section BuildSection(
        string localKey, string fullKey, Type type, object? defaults, string displayName, string? description, Path path)
    {
        var (fields, sections, arrays) = path.Visit(
            type, HasData(fullKey), () => CollectContent(fullKey, type, defaults, path));
        return new Section(
            Key:         localKey,
            Name:        displayName,
            Sections:    sections,
            Fields:      fields,
            Arrays:      arrays,
            Description: description);
    }

    private (Field[] fields, Section[] sections, ArrayField[] arrays) CollectContent(
        string fullKey, Type type, object? defaults, Path path)
    {
        var fields   = new List<Field>();
        var sections = new List<Section>();
        var arrays   = new List<ArrayField>();

        foreach (var prop in GetWritableProperties(type))
        {
            var propFullKey = $"{fullKey}:{prop.Name}";
            var underlying  = Nullable.GetUnderlyingType(prop.PropertyType) ?? prop.PropertyType;

            var propDisplay     = prop.GetCustomAttribute<DisplayAttribute>();
            var propName        = propDisplay?.GetName()        ?? prop.Name;
            var propDescription = propDisplay?.GetDescription();

            if (IsLeaf(underlying))
            {
                var isSensitive = IsSensitiveProperty(prop);
                var rawValue    = appConfiguration[propFullKey];
                var rawDefault  = BaseValue(propFullKey);
                // When no layer sets the value, the options keep what the class sets; secrets are never shown.
                var classDefault = isSensitive ? null : Format(ValueOf(prop, defaults));
                fields.Add(new Field(
                    Key:          prop.Name,
                    Name:         propName,
                    Type:         MapFieldType(underlying),
                    Value:        isSensitive ? Masked(rawValue)   : rawValue   ?? classDefault,
                    DefaultValue: isSensitive ? Masked(rawDefault) : rawDefault ?? classDefault,
                    IsSensitive:  isSensitive,
                    HasOverride:  rawValue != rawDefault,
                    Description:  propDescription,
                    Options:      GetEnumOptions(underlying)));
            }
            else if (TryGetCollectionElementType(underlying, out var elementType))
            {
                var element = Nullable.GetUnderlyingType(elementType) ?? elementType;
                if (!IsLeaf(element) && !path.MayEnter(element, HasData(propFullKey)))
                    continue;

                arrays.Add(BuildArrayField(
                    localKey:    prop.Name,
                    fullKey:     propFullKey,
                    elementType: element,
                    isSensitive: IsSensitiveProperty(prop),
                    displayName: propName,
                    description: propDescription,
                    path:        path));
            }
            else
            {
                if (!path.MayEnter(underlying, HasData(propFullKey)))
                    continue;

                sections.Add(BuildSection(
                    localKey:    prop.Name,
                    fullKey:     propFullKey,
                    type:        underlying,
                    defaults:    ValueOf(prop, defaults) ?? TryCreate(underlying),
                    displayName: propName,
                    description: propDescription,
                    path:        path));
            }
        }

        return (fields.ToArray(), sections.ToArray(), arrays.ToArray());
    }

    private ArrayField BuildArrayField(
        string localKey, string fullKey, Type elementType, bool isSensitive, string displayName, string? description,
        Path path)
    {
        var isSimple = IsLeaf(elementType);

        var allIndices = appConfiguration.GetSection(fullKey)
            .GetChildren()
            .Select(c => int.TryParse(c.Key, out var i) ? i : (int?)null)
            .Where(i => i.HasValue)
            .Select(i => i!.Value)
            .OrderBy(i => i)
            .ToArray();

        var baseIndices = new HashSet<int>(
            BaseChildKeys(fullKey)
                .Select(k => int.TryParse(k, out var i) ? i : (int?)null)
                .Where(i => i.HasValue)
                .Select(i => i!.Value));

        var items = allIndices
            .Select(idx => BuildArrayItem(
                index:           idx,
                itemFullPrefix:  $"{fullKey}:{idx}",
                elementType:     elementType,
                isSimple:        isSimple,
                isSensitive:     isSensitive,
                isDeletable:     !baseIndices.Contains(idx),
                path:            path))
            .ToArray();

        var template = BuildArrayTemplate(elementType, isSimple, isSensitive, path);

        return new ArrayField(
            Key:         localKey,
            Name:        displayName,
            Description: description,
            IsSimple:    isSimple,
            Items:       items,
            Template:    template);
    }

    private ArrayItem BuildArrayItem(
        int index, string itemFullPrefix, Type elementType, bool isSimple, bool isSensitive, bool isDeletable, Path path)
    {
        if (isSimple)
        {
            var rawValue   = appConfiguration[itemFullPrefix];
            var rawDefault = BaseValue(itemFullPrefix);
            return new ArrayItem(
                Index:        index,
                IsDeletable:  isDeletable,
                Value:        isSensitive ? Masked(rawValue)   : rawValue,
                DefaultValue: isSensitive ? Masked(rawDefault) : rawDefault,
                Type:         MapFieldType(elementType),
                IsSensitive:  isSensitive,
                HasOverride:  rawValue != rawDefault,
                Options:      GetEnumOptions(elementType),
                Fields:       [],
                Sections:     [],
                Arrays:       []);
        }

        var (fields, sections, arrays) = path.Visit(
            elementType, hasData: true, () => CollectContent(itemFullPrefix, elementType, TryCreate(elementType), path));
        return new ArrayItem(
            Index:        index,
            IsDeletable:  isDeletable,
            Value:        null,
            DefaultValue: null,
            Type:         null,
            IsSensitive:  false,
            HasOverride:  false,
            Options:      null,
            Fields:       fields,
            Sections:     sections,
            Arrays:       arrays);
    }

    private ArrayItem BuildArrayTemplate(Type elementType, bool isSimple, bool isSensitive, Path path)
    {
        if (isSimple)
        {
            return new ArrayItem(
                Index:        -1,
                IsDeletable:  true,
                Value:        null,
                DefaultValue: null,
                Type:         MapFieldType(elementType),
                IsSensitive:  isSensitive,
                HasOverride:  false,
                Options:      GetEnumOptions(elementType),
                Fields:       [],
                Sections:     [],
                Arrays:       []);
        }

        // A new item starts empty; the class defaults show what it gets for the values left empty.
        var (fields, sections, arrays) = path.Visit(
            elementType, hasData: false, () => CollectContent("__template", elementType, TryCreate(elementType), path));
        var emptyFields = fields
            .Select(f => f with { Value = null, DefaultValue = f.IsSensitive ? null : f.DefaultValue, HasOverride = false })
            .ToArray();

        return new ArrayItem(
            Index:        -1,
            IsDeletable:  true,
            Value:        null,
            DefaultValue: null,
            Type:         null,
            IsSensitive:  false,
            HasOverride:  false,
            Options:      null,
            Fields:       emptyFields,
            Sections:     sections,
            Arrays:       arrays);
    }

    /// <summary>The value set below ConfigWay, as the configuration would have it without ConfigWay.</summary>
    private string? BaseValue(string key)
    {
        for (var i = _baseProviders.Length - 1; i >= 0; i--)
        {
            if (_baseProviders[i].TryGet(key, out var value))
                return value;
        }

        return null;
    }

    private IEnumerable<string> BaseChildKeys(string key) =>
        _baseProviders
            .Aggregate(Enumerable.Empty<string>(), (earlier, provider) => provider.GetChildKeys(earlier, key))
            .Distinct(StringComparer.OrdinalIgnoreCase);

    private bool HasData(string key) => appConfiguration.GetSection(key).Exists();

    private static string? Masked(string? value) => value is null ? null : Mask;

    private static bool IsSensitiveProperty(PropertyInfo prop) =>
        prop.GetCustomAttribute<DataTypeAttribute>()?.DataType == DataType.Password;

    private static object? ValueOf(PropertyInfo prop, object? instance)
    {
        if (instance is null)
            return null;
        try
        {
            return prop.GetValue(instance);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>A new instance as the binder creates it, to read the defaults the class sets.</summary>
    private static object? TryCreate(Type type)
    {
        if (type.IsAbstract || type.IsInterface || (!type.IsValueType && type.GetConstructor(Type.EmptyTypes) is null))
            return null;
        try
        {
            return Activator.CreateInstance(type);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>A default value as configuration writes it; <c>null</c> when there is none to show.</summary>
    private static string? Format(object? value) => value switch
    {
        null                      => null,
        string text               => text.Length == 0 ? null : text,
        bool flag                 => flag ? bool.TrueString : bool.FalseString,
        Enum member               => member.ToString(),
        IFormattable formattable  => formattable.ToString(null, CultureInfo.InvariantCulture),
        _                         => null,
    };

    private static FieldType MapFieldType(Type t)
    {
        if (t == typeof(bool))  return FieldType.Bool;
        if (IsNumeric(t))       return FieldType.Number;
        if (t.IsEnum)           return FieldType.Enum;
        return FieldType.String;
    }

    private static EnumOption[]? GetEnumOptions(Type t)
    {
        if (!t.IsEnum) return null;
        return t.GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(f =>
            {
                var display = f.GetCustomAttribute<DisplayAttribute>();
                return new EnumOption(
                    Value:  f.Name,
                    Label:  display?.GetName() ?? f.Name,
                    Number: Convert.ToString(f.GetRawConstantValue(), CultureInfo.InvariantCulture)!);
            })
            .ToArray();
    }

    /// <summary>
    /// The types of the sections and items being built, from the options class down. A type that contains itself
    /// (a menu item with child items) would otherwise be followed forever.
    /// </summary>
    private sealed class Path
    {
        private readonly HashSet<Type> _types = [];
        private bool _withoutData;

        /// <summary>
        /// Whether to go into a section or collection of <paramref name="type"/>. A type already on the path is
        /// followed where the configuration has values for it, and one level further where it has none, so that
        /// the editor can add the first values there.
        /// </summary>
        public bool MayEnter(Type type, bool hasData) =>
            hasData || !_withoutData || !_types.Contains(type);

        /// <summary>Builds the content of <paramref name="type"/> with the type on the path.</summary>
        public T Visit<T>(Type type, bool hasData, Func<T> build)
        {
            var added = _types.Add(type);
            var withoutData = _withoutData;
            if (!added && !hasData)
                _withoutData = true;
            try
            {
                return build();
            }
            finally
            {
                if (added)
                    _types.Remove(type);
                _withoutData = withoutData;
            }
        }
    }
}
