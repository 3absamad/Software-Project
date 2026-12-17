using System.Text.RegularExpressions;

namespace PayLink.Modules.Billers.Catalog.Admin;

public sealed record CreateBiller(string Code, string Name, BillerProtocol? Protocol,
    int? TimeoutSeconds = null, CreateService? Service = null);

public sealed record UpdateBiller(string? Name = null, CatalogStatus? Status = null,
    BillerProtocol? Protocol = null, int? TimeoutSeconds = null);

public sealed record CreateService(string Code, string Name, decimal MinAmount, decimal MaxAmount,
    IReadOnlyList<InputFieldInfo> Fields);

public sealed record UpdateService(string? Name = null, CatalogStatus? Status = null,
    decimal? MinAmount = null, decimal? MaxAmount = null, IReadOnlyList<InputFieldInfo>? Fields = null);

internal static class CatalogRules
{
    public static bool ValidCode(string? value) => value is { Length: > 0 and <= 50 }
        && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-');

    public static bool ValidText(string? value, int length) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= length;

    public static bool ValidAmounts(decimal minimum, decimal maximum) =>
        minimum > 0 && minimum <= maximum && maximum <= 9999999999999999.99m
        && decimal.Round(minimum, 2) == minimum && decimal.Round(maximum, 2) == maximum;

    public static bool ValidService(CreateService request) =>
        ValidCode(request.Code) && ValidText(request.Name, 150)
        && ValidAmounts(request.MinAmount, request.MaxAmount) && ValidFields(request.Fields);

    public static bool ValidFields(IReadOnlyList<InputFieldInfo>? fields)
    {
        if (fields is null || fields.Count == 0)
            return false;

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var field in fields)
        {
            if (field is null || !ValidCode(field.FieldName) || !names.Add(field.FieldName)
                || !ValidText(field.FieldLabel, 100) || !ValidText(field.FieldType, 30))
                return false;

            if (field.ValidationRegex is not { } pattern)
                continue;
            if (!ValidText(pattern, 255))
                return false;

            try
            {
                _ = new Regex(pattern, RegexOptions.NonBacktracking, TimeSpan.FromMilliseconds(100));
            }
            catch (Exception e) when (e is ArgumentException or NotSupportedException)
            {
                return false;
            }
        }

        return true;
    }
}
