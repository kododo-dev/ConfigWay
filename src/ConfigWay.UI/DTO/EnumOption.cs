namespace Kododo.ConfigWay.UI.DTO;

/// <param name="Value">The name of the member, which configuration accepts in any case.</param>
/// <param name="Label">The display name.</param>
/// <param name="Number">The numeric value, which configuration accepts too.</param>
internal record EnumOption(string Value, string Label, string Number);
