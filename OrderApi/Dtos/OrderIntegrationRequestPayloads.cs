namespace OrderApi.Dtos;

public sealed class SubmitPreparingIntegrationPayload
{
    public int OrderId { get; set; }

    public DateTime? PrepareAt { get; set; }

    public string? PickupLocation { get; set; }

    public string RequestedByAuthUserKey { get; set; } = string.Empty;

    public string RequestedByName { get; set; } = string.Empty;

    public List<SubmitPreparingIntegrationItemPayload> Items { get; set; } = new();
}

public sealed class SubmitSubOrderPreparingOutboxPayload
{
    public int OrderId { get; set; }

    public int SubOrderId { get; set; }

    public DateTime? PrepareAt { get; set; }

    public string? PickupLocation { get; set; }

    public string TransportMode { get; set; } = string.Empty;

    public SubmitSubOrderPreparingOptionsDto? Options { get; set; }

    public string RequestedByAuthUserKey { get; set; } = string.Empty;

    public string RequestedByName { get; set; } = string.Empty;

    public string? AuthorizationHeader { get; set; }

    public List<SubmitSubOrderPreparingOutboxItemPayload> Items { get; set; } = new();

    public List<SubmitSubOrderPreparingOutboxImagePayload> Images { get; set; } = new();
}

public sealed class SubmitSubOrderPreparingOutboxItemPayload
{
    public int OrderSubItemId { get; set; }

    public decimal QtyPrepare { get; set; }

    public decimal BoxQty { get; set; }

    public string? PickupLocation { get; set; }

    public List<PrepareOrderItemLotDto> Lots { get; set; } = new();

    public string? Reason { get; set; }
}

public sealed class SubmitSubOrderPreparingOutboxImagePayload
{
    public string FileName { get; set; } = string.Empty;

    public string ContentType { get; set; } = "application/octet-stream";

    public string ContentBase64 { get; set; } = string.Empty;
}

public sealed class SubmitPreparingIntegrationItemPayload
{
    public int OrderItemId { get; set; }

    public decimal QtyPrepare { get; set; }

    public decimal BoxQty { get; set; }

    public string? Reason { get; set; }

    public string? PickupLocation { get; set; }

    public List<SubmitPreparingIntegrationLotPayload> Lots { get; set; } = new();
}

public sealed class SubmitPreparingIntegrationLotPayload
{
    public string LotNo { get; set; } = string.Empty;

    public string? PartNo { get; set; }

    public string? Description { get; set; }

    public string? Unit { get; set; }

    public decimal Qty { get; set; }

    public decimal TotalWeight { get; set; }

    public string? Location { get; set; }
}
