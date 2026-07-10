using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace OrderApi.Models;

public class OrderSubItemPrepareLot
{
    public int Id { get; set; }

    [Required]
    public int OrderSubItemId { get; set; }

    [ForeignKey(nameof(OrderSubItemId))]
    [JsonIgnore]
    public OrderSubItem? OrderSubItem { get; set; }

    public string LotNo { get; set; } = string.Empty;

    public string PartNo { get; set; } = string.Empty;

    public decimal Qty { get; set; }

    public decimal TotalWeight { get; set; }

    public string? Location { get; set; }

    public string? PickupLocation { get; set; }

    public string? Status { get; set; }

    public string? ShipmentId { get; set; }

    public DateTime? ShipmentAt { get; set; }

    public string? DeliveryBy { get; set; }

    public string? ReceivedBy { get; set; }

    public string? ReceivedByAuthUserKey { get; set; }

    public DateTime? ReceivedAt { get; set; }

    public string? RejectReason { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
