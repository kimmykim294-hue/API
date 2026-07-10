namespace OrderApi.Dtos;

public class CreateOrderItemByOrderIdDto
{
    public int OrderId { get; set; }
    public string MaterialNo { get; set; } = string.Empty;
    public string MaterialDes { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public decimal QtyRequest { get; set; }
    public string? LoadType { get; set; }
    public string LocationType { get; set; } = string.Empty;
    public string Station { get; set; } = string.Empty;
}
