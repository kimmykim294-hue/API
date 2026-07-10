namespace OrderApi.Domain;

public static class ReturnLotChangeStatusReason
{
    public const string QAHold = "QAHold";
    public const string Scrap = "Scrap";
    public const string Rejected = "Rejected";

    public static bool TryGetNewStatus(string? value, out int newStatus, out string normalizedReason)
    {
        normalizedReason = Normalize(value);
        newStatus = normalizedReason switch
        {
            QAHold => 3,
            Scrap => 4,
            Rejected => 6,
            _ => 0
        };

        return newStatus > 0;
    }

    public static bool IsSupported(string? value)
    {
        return TryGetNewStatus(value, out _, out _);
    }

    public static string Normalize(string? value)
    {
        var normalized = (value ?? string.Empty)
            .Trim()
            .Replace(" ", string.Empty)
            .Replace("-", string.Empty)
            .Replace("_", string.Empty)
            .ToUpperInvariant();

        return normalized switch
        {
            "QAHOLD" => QAHold,
            "SCRAP" => Scrap,
            "REJECTED" => Rejected,
            "REJECT" => Rejected,
            _ => value?.Trim() ?? string.Empty
        };
    }
}
