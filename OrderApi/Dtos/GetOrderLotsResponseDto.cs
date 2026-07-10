using System.Text.Json.Serialization;

namespace OrderApi.Dtos;

public class GetOrderLotsResponseDto
{
    [JsonPropertyOrder(1)]
    public List<SubOrderItemDto> Items { get; set; } = new();
}
