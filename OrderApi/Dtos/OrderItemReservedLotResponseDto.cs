using System.Text.Json.Serialization;

namespace OrderApi.Dtos;

public class OrderItemReservedLotResponseDto
{
    [JsonPropertyOrder(1)]
    public string LotNo { get; set; } = string.Empty;

    [JsonPropertyOrder(2)]
    public decimal? Qty { get; set; }

    [JsonPropertyOrder(3)]
    public string? Location { get; set; }

    [JsonPropertyOrder(4)]
    public string? PickupLocationName { get; set; }
}
