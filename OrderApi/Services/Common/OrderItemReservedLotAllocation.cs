namespace OrderApi.Services.Common;

public sealed class OrderItemReservedLotAllocation
{
    public string? ReservationId { get; set; }
    public string PartNo { get; set; } = string.Empty;
    public string LotNo { get; set; } = string.Empty;
    public string? LocationType { get; set; }
    public decimal ReservedQty { get; set; }
    public decimal TransferredQty { get; set; }
    public int? FromLocationId { get; set; }
    public int? ToLocationId { get; set; }
    public string? LocationSnapshot { get; set; }
}
