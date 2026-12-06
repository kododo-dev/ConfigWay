using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Kododo.ConfigWay.Core.Configuration;

namespace Kododo.ConfigWay;

/// <summary>
/// The configuration keys that belong to the registered options: their leaf properties and the items of their
/// collections, addressed by a numeric index.
/// </summary>
internal sealed class OptionKeys(IEnumerable<Options> options)
{
    private readonly Options[] _options = [.. options.OrderByDescending(o => o.Key.Length)];

    public bool Contains(string key) => TryGetType(key, out _);

    /// <summary>Finds the type of the property or collection item a key sets.</summary>
    public bool TryGetType(string key, [NotNullWhen(true)] out Type? type)
    {
        foreach (var o in _options)
        {
            if (key.Length > o.Key.Length + 1 &&
                key.StartsWith(o.Key + ":", StringComparison.OrdinalIgnoreCase) &&
                TryResolve(o.Type, key[(o.Key.Length + 1)..].Split(':'), out type))
                return true;
        }

        type = null;
        return false;
    }

    private static bool TryResolve(Type type, string[] segments, [NotNullWhen(true)] out Type? leaf)
    {
        leaf = null;
        var current = type;

        foreach (var segment in segments)
        {
            var underlying = Nullable.GetUnderlyingType(current) ?? current;
            if (TypeHelpers.IsLeaf(underlying))
                return false;

            if (TypeHelpers.TryGetCollectionElementType(underlying, out var elementType))
            {
                if (!int.TryParse(segment, NumberStyles.None, CultureInfo.InvariantCulture, out _))
                    return false;
                current = elementType;
            }
            else
            {
                var prop = TypeHelpers.GetWritableProperties(underlying)
                    .FirstOrDefault(p => p.Name.Equals(segment, StringComparison.OrdinalIgnoreCase));
                if (prop is null)
                    return false;
                current = prop.PropertyType;
            }
        }

        if (!TypeHelpers.IsLeaf(Nullable.GetUnderlyingType(current) ?? current))
            return false;

        leaf = current;
        return true;
    }
}
