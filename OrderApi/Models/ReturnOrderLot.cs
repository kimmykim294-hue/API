using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace OrderApi.Models;

public class ReturnOrderLot
{
    public int Id { get; set; }

    [Required]
    public int ReturnOrderId { get; set; }

    [ForeignKey(nameof(ReturnOrderId))]
    [JsonIgnore]
    public ReturnOrder? ReturnOrder { get; set; }

    [Required]
    public int OriginalPrepareLotId { get; set; }

    [ForeignKey(nameof(OriginalPrepareLotId))]
    [JsonIgnore]
    public OrderSubItemPrepareLot? OriginalPrepareLot { get; set; }

    [Required]
    public string LotNo { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
