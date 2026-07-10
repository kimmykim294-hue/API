using System.Text.Json.Serialization;

namespace OrderApi.Dtos;

public class GetSubOrdersResponseDto
{
    public int Page { get; set; }

    public int PageSize { get; set; }

    public int Total { get; set; }

    public int TotalPages { get; set; }

    public List<SubOrderListResponseItemDto> Data { get; set; } = new();
}

public class SubOrderListResponseItemDto
{
    public int Id { get; set; }

    public int OrderId { get; set; }

    public string OrderNo { get; set; } = string.Empty;

    public string SubOrderNo { get; set; } = string.Empty;

    public string CurrentStatus { get; set; } = string.Empty;

    public int ProgressPercent { get; set; }

    public int? TimeToUseMinutesLeft { get; set; }

    public string TimeToUseAlertLevel { get; set; } = "NORMAL";

    public bool IsLateNow { get; set; }

    public bool WasLate { get; set; }

    public DateTime? LateAt { get; set; }

    public string WONo { get; set; } = string.Empty;

    public string OrderType { get; set; } = OrderApi.Domain.OrderType.Normal;

    public string Line { get; set; } = string.Empty;

    public string Model { get; set; } = string.Empty;

    public string DropoffStation { get; set; } = string.Empty;

    public string DropoffStationCode { get; set; } = string.Empty;

    public DateTime? TimeToUse { get; set; }

    public string CreatedByName { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public DateTime? ConfirmAt { get; set; }

    public string? ConfirmByName { get; set; }

    public DateTime? PreparingAt { get; set; }

    public string? PreparingByName { get; set; }

    public DateTime? ShipmentAt { get; set; }

    public DateTime? ArriveAt { get; set; }

    public DateTime? CompleteAt { get; set; }

    public DateTime? CancelAt { get; set; }

    public string? CancelByName { get; set; }

    public string? CancelReason { get; set; }
}

public class SubOrderListItemDto
{
    [JsonPropertyOrder(1)]
    public int Id { get; set; }

    [JsonPropertyOrder(2)]
    public int OrderId { get; set; }

    [JsonPropertyOrder(3)]
    public string OrderNo { get; set; } = string.Empty;

    [JsonPropertyOrder(4)]
    public string SubOrderNo { get; set; } = string.Empty;

    [JsonPropertyOrder(5)]
    [JsonIgnore]
    public string LocationType { get; set; } = string.Empty;

    [JsonPropertyOrder(6)]
    [JsonIgnore]
    public string SourceLocation { get; set; } = string.Empty;

    [JsonPropertyOrder(7)]
    [JsonIgnore]
    public string? PickupLocation { get; set; }

    [JsonPropertyOrder(8)]
    [JsonIgnore]
    public string? TransportMode { get; set; }

    [JsonPropertyOrder(9)]
    public string CurrentStatus { get; set; } = string.Empty;

    [JsonPropertyOrder(10)]
    public int ProgressPercent { get; set; }

    [JsonPropertyOrder(11)]
    public int? TimeToUseMinutesLeft { get; set; }

    [JsonPropertyOrder(12)]
    public string TimeToUseAlertLevel { get; set; } = "NORMAL";

    [JsonPropertyOrder(13)]
    public bool IsLateNow { get; set; }

    [JsonPropertyOrder(14)]
    public bool WasLate { get; set; }

    [JsonPropertyOrder(15)]
    public DateTime? LateAt { get; set; }

    [JsonPropertyOrder(16)]
    [JsonIgnore]
    public DateTime? ConfirmAvailableAt { get; set; }

    [JsonPropertyOrder(17)]
    [JsonIgnore]
    public int? ConfirmMinutesLeft { get; set; }

    [JsonPropertyOrder(18)]
    [JsonIgnore]
    public bool CanConfirmNow { get; set; }

    [JsonPropertyOrder(19)]
    public string WONo { get; set; } = string.Empty;

    [JsonPropertyOrder(20)]
    public string Line { get; set; } = string.Empty;

    [JsonPropertyOrder(21)]
    public string Model { get; set; } = string.Empty;

    [JsonPropertyOrder(22)]
    public string DropoffStation { get; set; } = string.Empty;

    [JsonPropertyOrder(23)]
    public string DropoffStationCode { get; set; } = string.Empty;

    [JsonPropertyOrder(24)]
    public int? IdDropoff { get; set; }

    [JsonPropertyOrder(25)]
    public string Station { get; set; } = string.Empty;

    [JsonPropertyOrder(26)]
    public DateTime? TimeToUse { get; set; }

    [JsonPropertyOrder(27)]
    public string CreatedByName { get; set; } = string.Empty;

    [JsonPropertyOrder(28)]
    public DateTime CreatedAt { get; set; }

    [JsonPropertyOrder(29)]
    public DateTime? ConfirmAt { get; set; }

    [JsonPropertyOrder(30)]
    public string? ConfirmByName { get; set; }

    [JsonPropertyOrder(31)]
    public DateTime? PreparingAt { get; set; }

    [JsonPropertyOrder(32)]
    public string? PreparingByName { get; set; }

    [JsonPropertyOrder(33)]
    public DateTime? ShipmentAt { get; set; }

    [JsonPropertyOrder(34)]
    public DateTime? ArriveAt { get; set; }

    [JsonPropertyOrder(35)]
    public DateTime? CompleteAt { get; set; }

    [JsonPropertyOrder(36)]
    public DateTime? CancelAt { get; set; }

    [JsonPropertyOrder(37)]
    public string? CancelByName { get; set; }

    [JsonPropertyOrder(38)]
    [JsonIgnore]
    public string? CancelReason { get; set; }

    [JsonPropertyOrder(39)]
    [JsonIgnore]
    public DateTime? RejectAt { get; set; }

    [JsonPropertyOrder(40)]
    [JsonIgnore]
    public string? RejectByName { get; set; }

    [JsonPropertyOrder(41)]
    [JsonIgnore]
    public string? RejectReason { get; set; }

    [JsonPropertyOrder(42)]
    [JsonIgnore]
    public string? TMSOrderNo { get; set; }

    [JsonPropertyOrder(43)]
    [JsonIgnore]
    public DateTime? WarehouseAssignedAt { get; set; }

    [JsonPropertyOrder(44)]
    [JsonIgnore]
    public string? TmsDispatchLastError { get; set; }

    [JsonPropertyOrder(45)]
    [JsonIgnore]
    public int ItemCount { get; set; }

    [JsonPropertyOrder(46)]
    [JsonIgnore]
    public decimal QtyRequestTotal { get; set; }

    [JsonPropertyOrder(47)]
    [JsonIgnore]
    public decimal QtyPrepareTotal { get; set; }

    [JsonPropertyOrder(48)]
    [JsonIgnore]
    public decimal QtyReceiveTotal { get; set; }
}

public class SubOrderDetailDto : SubOrderListItemDto
{
    [JsonPropertyOrder(5)]
    public new string LocationType { get; set; } = string.Empty;

    [JsonPropertyOrder(7)]
    public new string? PickupLocation { get; set; }

    [JsonPropertyOrder(8)]
    public new string? TransportMode { get; set; }

    [JsonPropertyOrder(18)]
    public new bool CanConfirmNow { get; set; }

    [JsonPropertyOrder(19)]
    public string OrderType { get; set; } = OrderApi.Domain.OrderType.Normal;

    [JsonPropertyOrder(39)]
    public new string? TMSOrderNo { get; set; }

    [JsonPropertyOrder(35)]
    public new string? CancelReason { get; set; }

    [JsonPropertyOrder(32)]
    public List<SubOrderItemDto> Items { get; set; } = new();
}

public class SubOrderItemDto
{
    public int Id { get; set; }

    public int OrderSubOrderId { get; set; }

    public int OrderItemId { get; set; }

    public string Station { get; set; } = string.Empty;

    public string MaterialNo { get; set; } = string.Empty;

    public string MaterialDes { get; set; } = string.Empty;

    public string Unit { get; set; } = string.Empty;

    public string? LoadType { get; set; }

    public decimal QtyRequest { get; set; }

    public decimal QtyPrepare { get; set; }

    public decimal BoxQty { get; set; }

    public string? PickupLocation { get; set; }

    public decimal QtyReceive { get; set; }

    public string? PrepareReason { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<SubOrderItemPrepareLotDto>? Lots { get; set; }
}

public class SubOrderItemPrepareLotDto
{
    public int Id { get; set; }

    public int OrderSubItemId { get; set; }

    public string LotNo { get; set; } = string.Empty;

    public string PartNo { get; set; } = string.Empty;

    public decimal Qty { get; set; }

    public decimal TotalWeight { get; set; }

    public string? Location { get; set; }

    public string? PickupLocation { get; set; }

    public string? Status { get; set; }

    public string? ShipmentId { get; set; }

    public DateTime? ShipmentAt { get; set; }

    public string? DeliveryBy { get; set; }

    public string? ReceivedBy { get; set; }

    public DateTime? ReceivedAt { get; set; }

    public string? RejectReason { get; set; }
}

public class SubmitSubOrderPreparingDto
{
    public DateTime? PrepareAt { get; set; }

    public string? PickupLocation { get; set; }

    public string TransportMode { get; set; } = string.Empty;

    public SubmitSubOrderPreparingOptionsDto? Options { get; set; }

    public List<PrepareSubOrderItemDto> Items { get; set; } = new();
}

public class SubmitSubOrderPreparingOptionsDto
{
    public bool SkipGpsValidation { get; set; }

    public bool SkipPrintedValidation { get; set; }

    public bool SkipWorkOrderValidation { get; set; }

    public bool SkipLocationValidation { get; set; }

    public bool SkipLotDuplicateValidation { get; set; }

    public bool SkipReservedLotValidation { get; set; }

    public bool SkipManualLotValidation { get; set; }

    public bool SkipUniquenIdValidation { get; set; }

    public bool SkipUploadImagesValidation { get; set; }
}

public class PrepareSubOrderItemDto
{
    public int OrderSubItemId { get; set; }

    public decimal QtyPrepare { get; set; }

    public decimal BoxQty { get; set; }

    public string? PickupLocation { get; set; }

    public List<PrepareOrderItemLotDto> Lots { get; set; } = new();

    public string? Reason { get; set; }
}
