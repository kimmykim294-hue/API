namespace OrderApi.Models;

public class PickupLocationMapping
{
    public int Id { get; set; }

    public string WarehouseLocationCode { get; set; } = string.Empty;

    public string PickupLocationName { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}
