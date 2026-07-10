namespace OrderApi.Dtos;

public class ConfirmPreparingDto
{
    public DateTime? ConfirmAt { get; set; }
}

public class PrepareOrderItemDto
{
    public int OrderItemId { get; set; }
    public decimal QtyPrepare { get; set; }
    public decimal BoxQty { get; set; }
    public List<PrepareOrderItemLotDto> Lots { get; set; } = new();
    public string? Reason { get; set; }
}

public class PrepareOrderItemLotDto
{
    public string LotNo { get; set; } = string.Empty;
    public string? PartNo { get; set; }
    public string? Description { get; set; }
    public string? Unit { get; set; }
    public decimal Qty { get; set; }
    public decimal TotalWeight { get; set; }
    public string? Location { get; set; }
    public string? PickupLocation { get; set; }
}

public class SubmitPreparingDto
{
    public DateTime? PrepareAt { get; set; }
    public string? PickupLocation { get; set; }
    public string TransportMode { get; set; } = string.Empty;
    public List<PrepareOrderItemDto> Items { get; set; } = new();
}
