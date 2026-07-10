namespace OrderApi.Dtos;

public class OrderItemShipmentResponseDto
{
    public int Id { get; set; }
    public int? ShipmentHeaderId { get; set; }
    public int OrderItemId { get; set; }
    public string ShipmentGroupNo { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public decimal PlannedQty { get; set; }
    public decimal ReceivedQty { get; set; }
    public string? TmsReferenceId { get; set; }
    public string? TrackingNo { get; set; }
    public string? PickupLocation { get; set; }
    public string? FromLocation { get; set; }
    public string? ToLocation { get; set; }
    public string? DeliveryBy { get; set; }
    public string? DeliverySystem { get; set; }
    public string? ReceiverName { get; set; }
    public string? CancelReason { get; set; }
    public string? RejectReason { get; set; }
    public DateTime? DispatchAt { get; set; }
    public DateTime? PlannedAt { get; set; }
    public DateTime? IntransitAt { get; set; }
    public DateTime? PodAt { get; set; }
    public DateTime? ReceivedAt { get; set; }
    public DateTime? LastSyncAt { get; set; }
}
