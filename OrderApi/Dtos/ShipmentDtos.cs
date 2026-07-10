namespace OrderApi.Dtos;

public class ShipmentDetailResponseDto
{
    public int TotalLots { get; set; }
    public decimal TotalQty { get; set; }
    public List<ShipmentLotDetailDto> Lots { get; set; } = new();
}

public class ShipmentLotDetailDto
{
    public string ShipmentId { get; set; } = string.Empty;
    public int OrderId { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    public int SubOrderId { get; set; }
    public string SubOrderNo { get; set; } = string.Empty;
    public string LotNo { get; set; } = string.Empty;
    public decimal Qty { get; set; }
    public string? Status { get; set; }
    public DateTime? ShipmentAt { get; set; }
    public DateTime? ReceivedAt { get; set; }
    public string? DeliveryBy { get; set; }
    public string? TransportMode { get; set; }
}
