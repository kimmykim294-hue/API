using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace OrderApi.Models;

public class OrderSubItem
{
    public int Id { get; set; }

    [Required]
    public int OrderSubOrderId { get; set; }

    [ForeignKey(nameof(OrderSubOrderId))]
    [JsonIgnore]
    public OrderSubOrder? OrderSubOrder { get; set; }

    [Required]
    public int OrderItemId { get; set; }

    [ForeignKey(nameof(OrderItemId))]
    [JsonIgnore]
    public OrderItem? OrderItem { get; set; }

    public string MaterialNo { get; set; } = string.Empty;

    public string MaterialDes { get; set; } = string.Empty;

    public string Unit { get; set; } = string.Empty;

    public string? LotNo { get; set; }

    public string? SourceLocation { get; set; }

    public string? PickupLocation { get; set; }

    public decimal QtyRequest { get; set; }

    public decimal QtyPrepare { get; set; }

    public decimal BoxQty { get; set; }

    public decimal QtyReceive { get; set; }

    public string PrepareReason { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    [JsonIgnore]
    public List<OrderSubItemPrepareLot> PrepareLots { get; set; } = new();
}
