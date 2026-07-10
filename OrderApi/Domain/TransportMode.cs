namespace OrderApi.Domain;

public static class TransportMode
{
    public const string Amr = "AMR";
    public const string Manual = "MANUAL";
    public const string Fleet = "FLEET";

    public static string Normalize(string? value)
    {
        var normalized = (value ?? string.Empty)
            .Trim()
            .Replace(" ", "_")
            .Replace("-", "_")
            .ToUpperInvariant();

        return normalized switch
        {
            Amr => Amr,
            Manual => Manual,
            Fleet => Fleet,
            "" => string.Empty,
            _ => normalized
        };
    }

    public static bool IsSupported(string? value)
    {
        var normalized = Normalize(value);
        return normalized is Amr or Manual or Fleet;
    }
}
