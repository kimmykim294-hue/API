namespace OrderApi.Domain;

public static class ReturnOrderStatus
{
    public const string Pending = "PENDING";
    public const string Confirmed = "CONFIRMED";
    public const string Intransit = "INTRANSIT";
    public const string Takeout = "TAKEOUT";
    public const string Arrived = "ARRIVED";
    public const string Received = "RECEIVED";
    public const string Cancelled = "CANCELLED";

    public static string Normalize(string? value)
    {
        var normalized = (value ?? string.Empty)
            .Trim()
            .Replace(" ", "_")
            .Replace("-", "_")
            .ToUpperInvariant();

        return normalized switch
        {
            "" => Pending,
            Pending => Pending,
            Confirmed => Confirmed,
            Intransit => Intransit,
            "IN_TRANSIT" => Intransit,
            Takeout => Takeout,
            Arrived => Arrived,
            "ARRIVE" => Arrived,
            Received => Received,
            "RECEIVE" => Received,
            Cancelled => Cancelled,
            "CANCEL" => Cancelled,
            _ => normalized
        };
    }
}
