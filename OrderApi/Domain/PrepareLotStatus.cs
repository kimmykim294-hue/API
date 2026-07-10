namespace OrderApi.Domain;

public static class PrepareLotStatus
{
    public const string Pending = "PENDING";
    public const string Picked = "PICKED";
    public const string Arrived = "ARRIVED";
    public const string Delivered = "DELIVERED";
    public const string Reject = "REJECT";
    public const string Cancel = "CANCEL";
    public const string Failed = "FAILED";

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
            Picked => Picked,
            Arrived => Arrived,
            "ARRIVE" => Arrived,
            Delivered => Delivered,
            "COMPLETE" => Delivered,
            "COMPLETED" => Delivered,
            Reject => Reject,
            "REJECTED" => Reject,
            Cancel => Cancel,
            "CANCELLED" => Cancel,
            Failed => Failed,
            "FAIL" => Failed,
            _ => normalized
        };
    }

    public static bool IsDelivered(string? value)
    {
        return Normalize(value) == Delivered;
    }
}
