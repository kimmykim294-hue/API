using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;
using OrderApi.Domain;

namespace OrderApi.Models;

public class OrderSubOrder
{
    public int Id { get; set; }

    [Required]
    public int OrderId { get; set; }

    [ForeignKey(nameof(OrderId))]
    [JsonIgnore]
    public Order? Order { get; set; }

    [Required]
    public string SubOrderNo { get; set; } = string.Empty;

    public string SourceLocation { get; set; } = string.Empty;

    public string LocationType { get; set; } = string.Empty;

    public string OrderType { get; set; } = OrderApi.Domain.OrderType.Normal;

    public string? TransportMode { get; set; }

    public string CurrentStatus { get; set; } = OrderStatusMapper.ToDb(OrderStatus.ORDER_PLACED);

    public DateTime? TimeToUse { get; set; }

    public int? ConfirmById { get; set; }

    public string ConfirmByAuthUserKey { get; set; } = string.Empty;

    public string ConfirmByName { get; set; } = string.Empty;

    public DateTime? ConfirmAt { get; set; }

    public int? PreparingById { get; set; }

    public string PreparingByAuthUserKey { get; set; } = string.Empty;

    public string PreparingByName { get; set; } = string.Empty;

    public DateTime? PreparingAt { get; set; }

    public DateTime? ShipmentAt { get; set; }

    public DateTime? ArriveAt { get; set; }

    public DateTime? LastActivityAt { get; set; }

    public string? TmsOrderNo { get; set; }

    public DateTime? WarehouseAssignedAt { get; set; }

    public string? TmsDispatchLastError { get; set; }

    public int? CancelById { get; set; }

    public string CancelByAuthUserKey { get; set; } = string.Empty;

    public string CancelByName { get; set; } = string.Empty;

    public DateTime? CancelAt { get; set; }

    public string? CancelReason { get; set; }

    public int? RejectById { get; set; }

    public string RejectByAuthUserKey { get; set; } = string.Empty;

    public string RejectByName { get; set; } = string.Empty;

    public DateTime? RejectAt { get; set; }

    public string? RejectReason { get; set; }

    public DateTime? CompleteAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public List<OrderStepLog> OrderStepLogs { get; set; } = new();

    public List<OrderSubItem> SubItems { get; set; } = new();
}
