namespace OrderApi.Domain;

public static class OrderStatusMapper
{
    public static string ToDb(OrderStatus status) => status.ToString();

    public static bool TryFromDb(string? value, out OrderStatus status)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            status = default;
            return false;
        }

        return Enum.TryParse(value, true, out status);
    }
}
