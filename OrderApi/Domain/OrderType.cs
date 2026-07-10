namespace OrderApi.Domain;

public static class OrderType
{
    public const string Normal = "NORMAL";
    public const string Plan = "PLAN";

    public static string Normalize(string? value)
    {
        var normalized = (value ?? string.Empty).Trim().Replace(' ', '_').Replace('-', '_').ToUpperInvariant();
        return normalized switch
        {
            "" => Normal,
            Normal => Normal,
            Plan => Plan,
            "ORDER_PLAN" => Plan,
            "ORDERPLAN" => Plan,
            _ => normalized
        };
    }

    public static bool IsSupported(string? value)
    {
        var normalized = Normalize(value);
        return normalized is Normal or Plan;
    }

    public static bool IsPlan(string? value)
    {
        return Normalize(value) == Plan;
    }
}
