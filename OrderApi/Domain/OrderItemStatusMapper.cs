namespace OrderApi.Domain;

public static class OrderItemStatusMapper
{
    public static string ToDb(OrderItemStatus status) => status.ToString();

    public static bool TryFromDb(string? value, out OrderItemStatus status)
    {
        if (Enum.TryParse<OrderItemStatus>(value, true, out var parsed))
        {
            status = parsed;
            return true;
        }

        status = default;
        return false;
    }
}
