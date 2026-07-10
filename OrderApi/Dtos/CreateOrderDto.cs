namespace OrderApi.Dtos;

public class CreateOrderDto
{
    public string WoNo { get; set; } = string.Empty;

    public string Model { get; set; } = string.Empty;

    public string OrderType { get; set; } = OrderApi.Domain.OrderType.Normal;

    public string Line { get; set; } = string.Empty;

    public int IdDropoffStation { get; set; }

    public string DropoffStation { get; set; } = string.Empty;

    public string DropoffStationCode { get; set; } = string.Empty;

    public string Station { get; set; } = string.Empty;

    public DateTime? TimeToUse { get; set; }

    public List<CreateOrderItemDto> Items { get; set; } = new();
}

public class CreateOrderDraftResponseDto
{
    public int SourceOrderId { get; set; }
    public string SourceOrderNo { get; set; } = string.Empty;
    public CreateOrderDto Draft { get; set; } = new();
}
