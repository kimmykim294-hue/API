namespace OrderApi.Dtos;

public class OrderNotificationResponseDto
{
    public int Id { get; set; }
    public string Type { get; set; } = string.Empty;
    public string DeliveryBy { get; set; } = string.Empty;
    public int? SubOrderId { get; set; }
    public string SubOrderNo { get; set; } = string.Empty;
    public int? IdDropoff { get; set; }
    public string Dropoff { get; set; } = string.Empty;
    public string TransportMode { get; set; } = string.Empty;
    public string ShipmentId { get; set; } = string.Empty;
    public string? LotNo { get; set; }
    public decimal? LotQty { get; set; }
    public string MaterialDes { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? ActionUrl { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ReadAt { get; set; }
}
