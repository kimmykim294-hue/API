using System.Text.Json.Serialization;

namespace OrderApi.Dtos;

public class GetOrderByIdResponseDto
{
    [JsonPropertyOrder(1)]
    public int Id { get; set; }

    [JsonPropertyOrder(2)]
    public string OrderNo { get; set; } = string.Empty;

    [JsonPropertyOrder(3)]
    [JsonPropertyName("woNo")]
    public string WONo { get; set; } = string.Empty;

    [JsonPropertyOrder(4)]
    public string Model { get; set; } = string.Empty;

    [JsonPropertyOrder(5)]
    public string OrderType { get; set; } = OrderApi.Domain.OrderType.Normal;

    [JsonPropertyOrder(6)]
    public string Line { get; set; } = string.Empty;

    [JsonPropertyOrder(7)]
    public string DropoffStation { get; set; } = string.Empty;

    [JsonPropertyOrder(8)]
    public string Station { get; set; } = string.Empty;

    [JsonPropertyOrder(9)]
    public DateTime? TimeToUse { get; set; }

    [JsonPropertyOrder(10)]
    public int? TimeToUseMinutesLeft { get; set; }

    [JsonPropertyOrder(11)]
    public string TimeToUseAlertLevel { get; set; } = "NORMAL";

    [JsonPropertyOrder(12)]
    public bool IsLateNow { get; set; }

    [JsonPropertyOrder(13)]
    public bool WasLate { get; set; }

    [JsonPropertyOrder(14)]
    public DateTime? LateAt { get; set; }

    [JsonPropertyOrder(15)]
    public string CreatedByName { get; set; } = string.Empty;

    [JsonPropertyOrder(16)]
    public string CurrentStatus { get; set; } = string.Empty;

    [JsonPropertyOrder(17)]
    public DateTime CreatedAt { get; set; }

    [JsonPropertyOrder(18)]
    public DateTime? CompleteAt { get; set; }

    [JsonPropertyOrder(19)]
    [JsonPropertyName("progressPercent")]
    public int ProgressPercent { get; set; }

    [JsonPropertyOrder(20)]
    public List<GetOrderByIdSubOrderResponseDto> SubOrders { get; set; } = new();
}

public class GetOrderByIdSubOrderResponseDto
{
    public int Id { get; set; }

    public int OrderId { get; set; }

    public string SubOrderNo { get; set; } = string.Empty;

    public string LocationType { get; set; } = string.Empty;

    public string? PickupLocation { get; set; }

    public string CurrentStatus { get; set; } = string.Empty;

    public int? TimeToUseMinutesLeft { get; set; }

    public string TimeToUseAlertLevel { get; set; } = "NORMAL";

    public bool IsLateNow { get; set; }

    public bool WasLate { get; set; }

    public DateTime? LateAt { get; set; }

    public DateTime? ConfirmAvailableAt { get; set; }

    public int? ConfirmMinutesLeft { get; set; }

    public bool CanConfirmNow { get; set; }

    public int ProgressPercent { get; set; }
}
