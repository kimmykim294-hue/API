using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OrderApi.Models;

public class ProductionPlanItem
{
    public int Id { get; set; }

    [Required]
    public int ProductionPlanImportId { get; set; }

    [ForeignKey(nameof(ProductionPlanImportId))]
    public ProductionPlanImport? Import { get; set; }

    [Required]
    public string Line { get; set; } = string.Empty;

    [Required]
    public string Model { get; set; } = string.Empty;

    [Required]
    public string WoNo { get; set; } = string.Empty;

    public long WorkOrderSortKey { get; set; }

    public DateOnly StartDate { get; set; }

    public DateOnly EndDate { get; set; }

    public int PriorityRank { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
