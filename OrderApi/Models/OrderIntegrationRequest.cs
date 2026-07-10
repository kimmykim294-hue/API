using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace OrderApi.Models;

public class OrderIntegrationRequest
{
    public int Id { get; set; }

    [Required]
    public int OrderId { get; set; }

    [ForeignKey(nameof(OrderId))]
    [JsonIgnore]
    public Order? Order { get; set; }

    public int? SubOrderId { get; set; }

    [ForeignKey(nameof(SubOrderId))]
    [JsonIgnore]
    public OrderSubOrder? SubOrder { get; set; }

    [Required]
    public string RequestType { get; set; } = string.Empty;

    [Required]
    public string Status { get; set; } = string.Empty;

    [Required]
    public string PayloadJson { get; set; } = string.Empty;

    public int AttemptCount { get; set; }

    public string? LastErrorMessage { get; set; }

    [Required]
    public string WarehouseStatus { get; set; } = string.Empty;

    public int WarehouseAttemptCount { get; set; }

    public string? WarehouseLastErrorMessage { get; set; }

    public DateTime? WarehouseLockedAt { get; set; }

    public DateTime? WarehouseCompletedAt { get; set; }

    [Required]
    public string TmsStatus { get; set; } = string.Empty;

    public int TmsAttemptCount { get; set; }

    public string? TmsLastErrorMessage { get; set; }

    public DateTime? TmsLockedAt { get; set; }

    public DateTime? TmsCompletedAt { get; set; }

    public DateTime? LockedAt { get; set; }

    public DateTime? CompletedAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
