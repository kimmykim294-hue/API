using System.Text.Json.Serialization;

namespace OrderApi.Dtos;

public class TmsDeliveryOrderPayloadDto
{
    [JsonPropertyName("orderRef")]
    public string OrderRef { get; set; } = string.Empty;

    [JsonPropertyName("serviceWindow")]
    public TmsDeliveryOrderServiceWindowPayloadDto ServiceWindow { get; set; } = new();

    [JsonPropertyName("items")]
    public List<TmsDeliveryOrderItemPayloadDto> Items { get; set; } = new();

    [JsonPropertyName("priority")]
    public string? Priority { get; set; }

    [JsonPropertyName("notes")]
    public string Notes { get; set; } = string.Empty;

    [JsonPropertyName("requestedBy")]
    public string RequestedBy { get; set; } = string.Empty;

    [JsonPropertyName("requestedTransportMode")]
    public string? RequestedTransportMode { get; set; }

    [JsonPropertyName("requiresDropPod")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool RequiresDropPod { get; set; }

    [JsonPropertyName("requiresPickupPod")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool RequiresPickupPod { get; set; }

    [JsonPropertyName("selfManaged")]
    public bool SelfManaged { get; set; }
}

public class TmsDeliveryOrderServiceWindowPayloadDto
{
    [JsonPropertyName("earliestUtc")]
    public DateTime? EarliestUtc { get; set; }

    [JsonPropertyName("latestUtc")]
    public DateTime? LatestUtc { get; set; }
}

public class TmsDeliveryOrderItemPayloadDto
{
    [JsonPropertyName("itemId")]
    public string ItemId { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("pickupLocationCode")]
    public string PickupLocationCode { get; set; } = string.Empty;

    [JsonPropertyName("dropLocationCode")]
    public string DropLocationCode { get; set; } = string.Empty;

    [JsonPropertyName("loadUnitProfileCode")]
    public string LoadUnitProfileCode { get; set; } = string.Empty;

    [JsonPropertyName("dimensions")]
    public object? Dimensions { get; set; }

    [JsonPropertyName("weightKg")]
    public decimal WeightKg { get; set; }

    [JsonPropertyName("quantity")]
    public TmsDeliveryOrderQuantityPayloadDto Quantity { get; set; } = new();

    [JsonPropertyName("hazmat")]
    public object? Hazmat { get; set; }

    [JsonPropertyName("temperature")]
    public object? Temperature { get; set; }

    [JsonPropertyName("handlingInstructions")]
    public List<string> HandlingInstructions { get; set; } = new();
}

public class TmsDeliveryOrderQuantityPayloadDto
{
    [JsonPropertyName("value")]
    public decimal Value { get; set; }

    [JsonPropertyName("uom")]
    public string Uom { get; set; } = string.Empty;
}

public class TmsDispatchSyncResponseDto
{
    public string DispatchRef { get; set; } = string.Empty;
    public string? TmsOrderId { get; set; }
    public string? OrderStatus { get; set; }
    public string SyncStatus { get; set; } = string.Empty;
    public DateTime SyncedAt { get; set; }
    public string Message { get; set; } = string.Empty;
    public List<TmsDispatchItemSyncResponseDto> Items { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}

public class TmsDispatchItemSyncResponseDto
{
    public string ItemId { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? TripId { get; set; }
    public int? AttemptNumber { get; set; }
    public DateTime? DroppedOffAt { get; set; }
    public DateTime? PodScannedAt { get; set; }
    public string? PodScannedBy { get; set; }
    public string? PodMethod { get; set; }
}

public class TmsCreateDeliveryOrderResponseDto
{
    [JsonPropertyName("order")]
    public TmsCreateDeliveryOrderResponseOrderDto? Order { get; set; }

    [JsonPropertyName("warnings")]
    public List<string> Warnings { get; set; } = new();
}

public class TmsCreateDeliveryOrderResponseOrderDto
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("orderRef")]
    public string? OrderRef { get; set; }

    [JsonPropertyName("orderStatus")]
    public string? OrderStatus { get; set; }

    [JsonPropertyName("items")]
    public List<TmsCreateDeliveryOrderResponseItemDto> Items { get; set; } = new();
}

public class TmsCreateDeliveryOrderRootResponseDto : TmsCreateDeliveryOrderResponseOrderDto
{
    [JsonPropertyName("warnings")]
    public List<string> Warnings { get; set; } = new();
}

public class TmsCreateDeliveryOrderResponseItemDto
{
    [JsonPropertyName("itemId")]
    public string ItemId { get; set; } = string.Empty;

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("tripId")]
    public string? TripId { get; set; }

    [JsonPropertyName("attemptNumber")]
    public int? AttemptNumber { get; set; }

    [JsonPropertyName("droppedOffAt")]
    public DateTime? DroppedOffAt { get; set; }

    [JsonPropertyName("podScannedAt")]
    public DateTime? PodScannedAt { get; set; }

    [JsonPropertyName("podScannedBy")]
    public string? PodScannedBy { get; set; }

    [JsonPropertyName("podMethod")]
    public string? PodMethod { get; set; }
}
