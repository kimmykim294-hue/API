using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OrderApi.Models;

public class ProductionPlanImportRevision
{
    public int Id { get; set; }

    [Required]
    public int ProductionPlanImportId { get; set; }

    [ForeignKey(nameof(ProductionPlanImportId))]
    public ProductionPlanImport? Import { get; set; }

    public int RevisionNo { get; set; }

    [Required]
    public string UpdatedBy { get; set; } = string.Empty;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public string? Remark { get; set; }

    public int ChangeCount { get; set; }

    public bool IsCurrent { get; set; } = true;

    [Required]
    public string FileName { get; set; } = string.Empty;

    public DateOnly StartDate { get; set; }

    public DateOnly StartEnd { get; set; }

    public int TotalItems { get; set; }
}
