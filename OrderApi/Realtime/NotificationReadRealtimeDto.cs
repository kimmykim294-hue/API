namespace OrderApi.Realtime;

public sealed class NotificationReadRealtimeDto
{
    public string RecipientAuthUserKey { get; set; } = string.Empty;

    public int NotificationId { get; set; }

    public string ShipmentId { get; set; } = string.Empty;

    public IReadOnlyCollection<string> LotNos { get; set; } = Array.Empty<string>();

    public int AffectedCount { get; set; }

    public DateTime ReadAt { get; set; }
}
