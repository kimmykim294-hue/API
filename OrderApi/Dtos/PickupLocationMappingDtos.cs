namespace OrderApi.Dtos;

public class PickupLocationMappingResponseDto
{
    public int Id { get; set; }
    public string WarehouseLocationCode { get; set; } = string.Empty;
    public string PickupLocationName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class CreatePickupLocationMappingsDto
{
    public List<string> WarehouseLocationCodes { get; set; } = [];
    public string PickupLocationName { get; set; } = string.Empty;
}

public class UpdatePickupLocationMappingDto
{
    public string WarehouseLocationCode { get; set; } = string.Empty;
    public string PickupLocationName { get; set; } = string.Empty;
}
