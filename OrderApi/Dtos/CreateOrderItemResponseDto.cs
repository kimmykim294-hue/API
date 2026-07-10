
using System.Text.Json.Serialization;

namespace OrderApi.Dtos;

public class CreateOrderItemResponseDto
{
    [JsonPropertyOrder(1)]
    public int Id { get; set; }

    [JsonPropertyOrder(2)]
    public int OrderId { get; set; }

    [JsonPropertyOrder(3)]
    public int WorkOrderMaterialId { get; set; }

    [JsonPropertyOrder(4)]
    public int? MaterialRequestId { get; set; }

    [JsonPropertyOrder(5)]
    public string MaterialNo { get; set; } = string.Empty;

    [JsonPropertyOrder(6)]
    public string MaterialDes { get; set; } = string.Empty;

    [JsonPropertyOrder(7)]
    public string Unit { get; set; } = string.Empty;

    [JsonPropertyOrder(8)]
    public string? LoadType { get; set; }

    [JsonPropertyOrder(9)]
    public string? LocationType { get; set; }

    [JsonPropertyOrder(10)]
    public string? PickupLocation { get; set; }

    [JsonPropertyOrder(11)]
    public int? IdDropoffStation { get; set; }

    [JsonPropertyOrder(12)]
    public string DropoffStation { get; set; } = string.Empty;

    [JsonPropertyOrder(13)]
    public string DropoffStationCode { get; set; } = string.Empty;

    [JsonPropertyOrder(14)]
    public string Station { get; set; } = string.Empty;

    [JsonPropertyOrder(15)]
    public decimal QtyRequest { get; set; }

    [JsonPropertyOrder(16)]
    public decimal QtyPrepare { get; set; }

    [JsonPropertyOrder(17)]
    public decimal BoxQty { get; set; }

    [JsonPropertyOrder(18)]
    public decimal QtyReceive { get; set; }

    [JsonPropertyOrder(19)]
    public string? PrepareReason { get; set; }

    [JsonPropertyOrder(20)]
    public List<OrderItemReservedLotResponseDto> ReservedLots { get; set; } = new();

    [JsonPropertyOrder(21)]
    public List<OrderItemPrepareLotResponseDto> Lots { get; set; } = new();
}

public class OrderItemPrepareLotResponseDto
{
    public int Id { get; set; }
    public string LotNo { get; set; } = string.Empty;
    public string PartNo { get; set; } = string.Empty;
    public decimal Qty { get; set; }
    public decimal TotalWeight { get; set; }
    public string? Location { get; set; }
    public string? Status { get; set; }
    public string? ShipmentId { get; set; }
    public string? DeliveryBy { get; set; }
    public string? ReceivedBy { get; set; }
    public DateTime? ReceivedAt { get; set; }
    public string? RejectReason { get; set; }
}
