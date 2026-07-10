namespace OrderApi.Dtos;

public class CreateOrderItemDto
{
    public string MaterialNo { get; set; } = string.Empty;

    public string MaterialDes { get; set; } = string.Empty;

    public string Unit { get; set; } = string.Empty;

    public decimal QtyRequest { get; set; }

    public int? IdDropoffStation { get; set; }

    public string DropoffStation { get; set; } = string.Empty;

    public string DropoffStationCode { get; set; } = string.Empty;

    public string Station { get; set; } = string.Empty;

    public string? LoadType { get; set; }

    public List<CreateOrderItemAllocationDto> Allocations { get; set; } = new();
}

public class CreateOrderItemAllocationDto
{
    public string LocationType { get; set; } = string.Empty;

    public decimal QtyRequest { get; set; }
}
