namespace OrderApi.Dtos;

public class CreateOrderItemShipmentDispatchDto
{
    public DateTime? DispatchAt { get; set; }
    public string? TmsReferenceId { get; set; }
    public List<CreateOrderItemShipmentDispatchItemDto> Items { get; set; } = new();
}

public class CreateShipmentLotsDto
{
    public string ShipmentId { get; set; } = string.Empty;
    public string? DeliveryBy { get; set; }
    public List<CreateShipmentLotDto> Lots { get; set; } = new();
}

public class CreateShipmentLotDto
{
    public string LotNo { get; set; } = string.Empty;
}

public class CreateShipmentLotsResponseDto
{
    public string ShipmentId { get; set; } = string.Empty;
    public string? DeliveryBy { get; set; }
    public int UpdatedLots { get; set; }
    public List<string> LotNos { get; set; } = new();
}

public class CompleteShipmentLotsDto
{
    public int? NotificationId { get; set; }
    public string? ReceivedBy { get; set; }
    public DateTime? ReceivedAt { get; set; }
    public List<CompleteShipmentLotDto> Lots { get; set; } = new();
}

public class ArriveShipmentLotsDto
{
    public List<CreateShipmentLotDto> Lots { get; set; } = new();
}

public class CompleteShipmentLotDto
{
    public string LotNo { get; set; } = string.Empty;
    public string? RejectReason { get; set; }
}

public class CreateOrderItemShipmentDispatchItemDto
{
    public int OrderItemId { get; set; }
    public decimal QtyDispatch { get; set; }
}

public class CreateOrderItemShipmentDispatchResponseDto
{
    public int ShipmentId { get; set; }
    public string ShipmentGroupNo { get; set; } = string.Empty;
    public DateTime DispatchAt { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? TmsReferenceId { get; set; }
    public List<OrderItemShipmentResponseDto> Shipments { get; set; } = new();
}

public class PlanOrderItemShipmentDto
{
    public DateTime? PlannedAt { get; set; }
    public string DeliveryBy { get; set; } = string.Empty;
    public string DeliverySystem { get; set; } = string.Empty;
}

public class StartOrderItemShipmentIntransitDto
{
    public DateTime? StartAt { get; set; }
    public string TrackingNo { get; set; } = string.Empty;
}

public class ConfirmOrderItemShipmentPodDto
{
    public DateTime? PodAt { get; set; }
}

public class CompleteOrderItemShipmentPointDto
{
    public DateTime? ReceivedAt { get; set; }
    public string ReceiverName { get; set; } = string.Empty;
    public decimal ReceivedQty { get; set; }
}

public class CompleteOrderItemShipmentDto
{
    public DateTime? ReceivedAt { get; set; }
    public string ReceiverName { get; set; } = string.Empty;
    public List<CompleteOrderItemShipmentLineDto> Items { get; set; } = new();
}

public class CompleteOrderItemShipmentLineDto
{
    public int ShipmentId { get; set; }
    public decimal ReceivedQty { get; set; }
}

public class CancelOrderItemShipmentDto
{
    public DateTime? CancelAt { get; set; }
    public string Reason { get; set; } = string.Empty;
    public List<int> ShipmentIds { get; set; } = new();
}
