using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace OrderApi.Models;

public class OrderTimelineSnapshot
{
    [Key]
    public int OrderId { get; set; }

    [ForeignKey(nameof(OrderId))]
    [JsonIgnore]
    public Order? Order { get; set; }

    public DateTime? PreparingAt { get; set; }

    public string PreparingByName { get; set; } = string.Empty;

    public DateTime? CancelAt { get; set; }

    public string CancelByName { get; set; } = string.Empty;

    public string CancelReason { get; set; } = string.Empty;

    public DateTime? CompleteAt { get; set; }

    public string CompleteByAuthUserKey { get; set; } = string.Empty;

    public string CompleteByName { get; set; } = string.Empty;

    public DateTime? ShipmentAt { get; set; }

    public int ShipmentRoundCount { get; set; }

    public int CompleteRoundCount { get; set; }

    public string ShipmentRoundsJson { get; set; } = "[]";

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
