namespace OrderApi.Services.Common;

public static class LineNameNormalizer
{
    public static string NormalizeKey(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = value.Trim().ToUpperInvariant();
        normalized = StripKnownPrefix(normalized);

        return string.IsNullOrWhiteSpace(normalized) ? string.Empty : normalized;
    }

    public static string NormalizeDisplayName(string? value, string emptyValue = "Unknown")
    {
        var normalized = NormalizeKey(value);
        return string.IsNullOrWhiteSpace(normalized) ? emptyValue : normalized;
    }

    private static string StripKnownPrefix(string value)
    {
        foreach (var prefix in KnownPrefixes)
        {
            if (value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return value[prefix.Length..].TrimStart('-', '_', ' ');
            }
        }

        return value;
    }

    private static readonly string[] KnownPrefixes =
    [
        "LINE-",
        "LINE_",
        "LINE "
    ];
}
