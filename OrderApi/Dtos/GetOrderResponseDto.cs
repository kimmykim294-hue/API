namespace OrderApi.Dtos;

public class GetOrderResponseDto
{
    public int Id { get; set; }

    public string OrderNo { get; set; } = string.Empty;

    public string Line { get; set; } = string.Empty;

    public string WONo { get; set; } = string.Empty;

    public string OrderType { get; set; } = OrderApi.Domain.OrderType.Normal;

    public string DropoffStation { get; set; } = string.Empty;

    public string Station { get; set; } = string.Empty;

    public DateTime? TimeToUse { get; set; }

    public int? TimeToUseMinutesLeft { get; set; }

    public string TimeToUseAlertLevel { get; set; } = "NORMAL";

    public bool IsLateNow { get; set; }

    public bool WasLate { get; set; }

    public DateTime? LateAt { get; set; }

    public string CurrentStatus { get; set; } = string.Empty;

    public int ProgressPercent { get; set; }

    public DateTime? CancelAt { get; set; }

    public string? CancelByName { get; set; }

    public string? CancelReason { get; set; }
}
