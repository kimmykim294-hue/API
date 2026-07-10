namespace OrderApi.Dtos;

public class SearchPrepareLotsDto
{
    public string PartNo { get; set; } = string.Empty;
    public string WorkOrder { get; set; } = string.Empty;
    public string LocationType { get; set; } = "Warehouse";
}

public class SearchPrepareLotsResponseDto
{
    public string PartNo { get; set; } = string.Empty;
    public string WorkOrder { get; set; } = string.Empty;
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int Total { get; set; }
    public int TotalPages { get; set; }
    public List<PrepareLotOptionDto> Lots { get; set; } = new();
}

public class PrepareLotOptionDto
{
    public string LotNo { get; set; } = string.Empty;
    public string PartNo { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Unit { get; set; }
    public decimal TotalWeight { get; set; }
    public string Location { get; set; } = string.Empty;
    public decimal Available { get; set; }
}
