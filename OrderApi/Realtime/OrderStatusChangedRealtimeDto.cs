namespace OrderApi.Realtime;

public sealed class OrderStatusChangedRealtimeDto
{
    public string EventType { get; set; } = RealtimeEventNames.OrderStatusChanged;

    public int OrderId { get; set; }

    public int? SubOrderId { get; set; }

    public string OrderNo { get; set; } = string.Empty;

    public string? SubOrderNo { get; set; }

    public string Line { get; set; } = string.Empty;

    public string LocationType { get; set; } = string.Empty;

    public string DropoffStation { get; set; } = string.Empty;

    public string? CreatedByAuthUserKey { get; set; }

    public string? PreviousStatus { get; set; }

    public string CurrentStatus { get; set; } = string.Empty;

    public int ProgressPercent { get; set; }

    public DateTime ChangedAt { get; set; }

    public string? ChangedByAuthUserKey { get; set; }
}
