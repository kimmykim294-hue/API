namespace OrderApi.Realtime;

public sealed class NotificationCreatedRealtimeDto
{
    public string RecipientAuthUserKey { get; set; } = string.Empty;

    public string ShipmentId { get; set; } = string.Empty;

    public IReadOnlyCollection<string> LotNos { get; set; } = Array.Empty<string>();

    public int CreatedCount { get; set; }

    public DateTime CreatedAt { get; set; }
}
