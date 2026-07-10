using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OrderApi.Models;

public class OrderNotification
{
    public int Id { get; set; }

    [Required]
    public string Type { get; set; } = string.Empty;

    [Required]
    public string RecipientAuthUserKey { get; set; } = string.Empty;

    public int? RecipientUserId { get; set; }

    public string RecipientDisplayName { get; set; } = string.Empty;

    public int? OrderId { get; set; }

    [ForeignKey(nameof(OrderId))]
    public Order? Order { get; set; }

    public string OrderNo { get; set; } = string.Empty;

    public string Line { get; set; } = string.Empty;

    public string DeliveryBy { get; set; } = string.Empty;

    public string TransportMode { get; set; } = string.Empty;

    public string ShipmentId { get; set; } = string.Empty;

    public string? LotNo { get; set; }

    public string MaterialNo { get; set; } = string.Empty;

    public string MaterialDes { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    public string? ActionUrl { get; set; }

    [Required]
    public string DedupeKey { get; set; } = string.Empty;

    public bool IsRead { get; set; }

    public DateTime? ReadAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
