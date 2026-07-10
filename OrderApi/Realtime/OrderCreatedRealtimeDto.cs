namespace OrderApi.Realtime;

public sealed class OrderCreatedRealtimeDto
{
    public string EventType { get; set; } = RealtimeEventNames.OrderCreated;

    public int OrderId { get; set; }

    public string OrderNo { get; set; } = string.Empty;

    public string Line { get; set; } = string.Empty;

    public string DropoffStation { get; set; } = string.Empty;

    public string OrderType { get; set; } = string.Empty;

    public string? CreatedByAuthUserKey { get; set; }

    public DateTime CreatedAt { get; set; }
}
