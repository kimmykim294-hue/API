using System.Text.Json.Serialization;

namespace OrderApi.Dtos;

public class CreateOrderResponseDto
{
    [JsonPropertyOrder(1)]
    public int Id { get; set; }

    [JsonPropertyOrder(2)]
    public string OrderNo { get; set; } = string.Empty;

    [JsonPropertyOrder(3)]
    public string Line { get; set; } = string.Empty;

    [JsonPropertyOrder(4)]
    public string WONo { get; set; } = string.Empty;

    [JsonPropertyOrder(5)]
    public string Model { get; set; } = string.Empty;

    [JsonPropertyOrder(6)]
    public string OrderType { get; set; } = OrderApi.Domain.OrderType.Normal;

    [JsonPropertyOrder(7)]
    public int? IdDropoffStation { get; set; }

    [JsonPropertyOrder(8)]
    public string DropoffStation { get; set; } = string.Empty;

    [JsonPropertyOrder(9)]
    public string DropoffStationCode { get; set; } = string.Empty;

    [JsonPropertyOrder(10)]
    public string Station { get; set; } = string.Empty;

    [JsonPropertyOrder(11)]
    public DateTime? TimeToUse { get; set; }

    [JsonPropertyOrder(12)]
    public int? TimeToUseMinutesLeft { get; set; }

    [JsonPropertyOrder(13)]
    public string TimeToUseAlertLevel { get; set; } = "NORMAL";

    [JsonPropertyOrder(14)]
    public bool IsLateNow { get; set; }

    [JsonPropertyOrder(15)]
    public bool WasLate { get; set; }

    [JsonPropertyOrder(16)]
    public DateTime? LateAt { get; set; }

    [JsonPropertyOrder(17)]
    public string CreatedByName { get; set; } = string.Empty;

    [JsonPropertyOrder(18)]
    public string CurrentStatus { get; set; } = string.Empty;

    [JsonPropertyOrder(19)]
    public int ProgressPercent { get; set; }

    [JsonPropertyOrder(20)]
    public DateTime CreatedAt { get; set; }

    [JsonPropertyOrder(21)]
    public string? TMSOrderNo { get; set; }

    [JsonPropertyOrder(22)]
    public string WarehouseMaterialRequestSyncStatus { get; set; } = string.Empty;

    [JsonPropertyOrder(23)]
    public int WarehouseMaterialRequestSyncAttemptCount { get; set; }

    [JsonPropertyOrder(24)]
    public string? WarehouseMaterialRequestSyncLastError { get; set; }

    [JsonPropertyOrder(25)]
    public DateTime? WarehouseMaterialRequestSyncLastAttemptAt { get; set; }

    [JsonPropertyOrder(26)]
    public List<CreateOrderItemResponseDto> OrderItems { get; set; } = new();

    [JsonPropertyOrder(27)]
    public List<OrderSubOrderResponseDto> SubOrders { get; set; } = new();

    [JsonPropertyOrder(28)]
    public string? ReserveMessage { get; set; }
}

public class OrderSubOrderResponseDto
{
    [JsonPropertyOrder(1)]
    public int Id { get; set; }

    [JsonPropertyOrder(2)]
    public int OrderId { get; set; }

    [JsonPropertyOrder(3)]
    public string SubOrderNo { get; set; } = string.Empty;

    [JsonPropertyOrder(4)]
    public string DropoffStation { get; set; } = string.Empty;

    [JsonPropertyOrder(5)]
    public string DropoffStationCode { get; set; } = string.Empty;

    [JsonPropertyOrder(6)]
    public string LocationType { get; set; } = string.Empty;

    [JsonPropertyOrder(7)]
    public string SourceLocation { get; set; } = string.Empty;

    [JsonPropertyOrder(8)]
    public string? PickupLocation { get; set; }

    [JsonPropertyOrder(9)]
    public string? TransportMode { get; set; }

    [JsonPropertyOrder(10)]
    public string CurrentStatus { get; set; } = string.Empty;

    [JsonPropertyOrder(11)]
    public int ProgressPercent { get; set; }

    [JsonPropertyOrder(12)]
    public DateTime? TimeToUse { get; set; }

    [JsonPropertyOrder(13)]
    public int? TimeToUseMinutesLeft { get; set; }

    [JsonPropertyOrder(14)]
    public string TimeToUseAlertLevel { get; set; } = "NORMAL";

    [JsonPropertyOrder(15)]
    public bool IsLateNow { get; set; }

    [JsonPropertyOrder(16)]
    public bool WasLate { get; set; }

    [JsonPropertyOrder(17)]
    public DateTime? LateAt { get; set; }

    [JsonPropertyOrder(18)]
    public DateTime? ConfirmAvailableAt { get; set; }

    [JsonPropertyOrder(19)]
    public int? ConfirmMinutesLeft { get; set; }

    [JsonPropertyOrder(20)]
    public bool CanConfirmNow { get; set; }

    [JsonPropertyOrder(21)]
    public DateTime? ConfirmAt { get; set; }

    [JsonPropertyOrder(22)]
    public string? ConfirmByName { get; set; }

    [JsonPropertyOrder(23)]
    public DateTime? PreparingAt { get; set; }

    [JsonPropertyOrder(24)]
    public string? PreparingByName { get; set; }

    [JsonPropertyOrder(25)]
    public DateTime? ShipmentAt { get; set; }

    [JsonPropertyOrder(26)]
    public DateTime? CancelAt { get; set; }

    [JsonPropertyOrder(27)]
    public string? CancelByName { get; set; }

    [JsonPropertyOrder(28)]
    public string? CancelReason { get; set; }

    [JsonPropertyOrder(29)]
    public DateTime? RejectAt { get; set; }

    [JsonPropertyOrder(30)]
    public string? RejectByName { get; set; }

    [JsonPropertyOrder(31)]
    public string? RejectReason { get; set; }

    [JsonPropertyOrder(32)]
    public DateTime? CompleteAt { get; set; }

    [JsonPropertyOrder(33)]
    public string? TMSOrderNo { get; set; }

    [JsonPropertyOrder(34)]
    public DateTime? WarehouseAssignedAt { get; set; }

    [JsonPropertyOrder(35)]
    public string? TmsDispatchLastError { get; set; }

    [JsonPropertyOrder(36)]
    public DateTime CreatedAt { get; set; }

    [JsonPropertyOrder(37)]
    public List<OrderSubItemResponseDto> SubItems { get; set; } = new();
}

public class OrderSubItemResponseDto
{
    [JsonPropertyOrder(1)]
    public int Id { get; set; }

    [JsonPropertyOrder(2)]
    public int OrderSubOrderId { get; set; }

    [JsonPropertyOrder(3)]
    public int OrderItemId { get; set; }

    [JsonPropertyOrder(4)]
    public string MaterialNo { get; set; } = string.Empty;

    [JsonPropertyOrder(5)]
    public string MaterialDes { get; set; } = string.Empty;

    [JsonPropertyOrder(6)]
    public string Unit { get; set; } = string.Empty;

    [JsonPropertyOrder(7)]
    public string? LotNo { get; set; }

    [JsonPropertyOrder(8)]
    public string? SourceLocation { get; set; }

    [JsonPropertyOrder(9)]
    public string? PickupLocation { get; set; }

    [JsonPropertyOrder(10)]
    public decimal QtyRequest { get; set; }

    [JsonPropertyOrder(11)]
    public decimal QtyPrepare { get; set; }

    [JsonPropertyOrder(12)]
    public decimal BoxQty { get; set; }

    [JsonPropertyOrder(13)]
    public decimal QtyReceive { get; set; }

    [JsonPropertyOrder(14)]
    public string? PrepareReason { get; set; }
}
