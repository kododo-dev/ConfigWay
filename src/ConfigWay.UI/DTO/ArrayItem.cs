namespace Kododo.ConfigWay.UI.DTO;

internal record ArrayItem(
    int Index,
    bool IsDeletable,
    string? Value,
    string? DefaultValue,
    FieldType? Type,
    bool IsSensitive,
    bool HasOverride,
    EnumOption[]? Options,
    Field[] Fields,
    Section[] Sections,
    ArrayField[] Arrays);
