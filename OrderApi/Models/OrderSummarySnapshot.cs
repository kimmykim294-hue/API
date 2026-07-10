using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace OrderApi.Models;

public class OrderSummarySnapshot
{
    [Key]
    public int OrderId { get; set; }

    [ForeignKey(nameof(OrderId))]
    [JsonIgnore]
    public Order? Order { get; set; }

    public string OrderNo { get; set; } = string.Empty;

    public string WONo { get; set; } = string.Empty;

    public string Model { get; set; } = string.Empty;

    public string OrderType { get; set; } = OrderApi.Domain.OrderType.Normal;

    public string CurrentStatus { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public string CreatedByAuthUserKey { get; set; } = string.Empty;

    public string CreatedByName { get; set; } = string.Empty;

    public string Line { get; set; } = string.Empty;

    public int? IdDropoffStation { get; set; }

    public string DropoffStation { get; set; } = string.Empty;

    public string Station { get; set; } = string.Empty;

    public string? TmsDispatchRef { get; set; }

    public DateTime? TimeToUse { get; set; }

    public DateTime? PreparingAt { get; set; }

    public string? PreparingByName { get; set; }

    public DateTime? CancelAt { get; set; }

    public string? CancelByName { get; set; }

    public string? CancelReason { get; set; }

    public DateTime? ShipmentAt { get; set; }

    public DateTime? CompleteAt { get; set; }

    public string CompleteByAuthUserKey { get; set; } = string.Empty;

    public string? CompleteByName { get; set; }

    public int ShipmentRoundCount { get; set; }

    public int CompleteRoundCount { get; set; }

    public string ShipmentRoundsJson { get; set; } = "[]";

    public string SearchText { get; set; } = string.Empty;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
