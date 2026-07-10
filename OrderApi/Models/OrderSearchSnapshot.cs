using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace OrderApi.Models;

public class OrderSearchSnapshot
{
    [Key]
    public int OrderId { get; set; }

    [ForeignKey(nameof(OrderId))]
    [JsonIgnore]
    public Order? Order { get; set; }

    public string SearchText { get; set; } = string.Empty;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
