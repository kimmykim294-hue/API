using System.ComponentModel.DataAnnotations;

namespace OrderApi.Models;

public class ProductionPlanImport
{
    public int Id { get; set; }

    [Required]
    public string FileName { get; set; } = string.Empty;

    [Required]
    public string UploadedBy { get; set; } = string.Empty;

    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

    public DateOnly StartDate { get; set; }

    public DateOnly StartEnd { get; set; }

    public int TotalItems { get; set; }

    public List<ProductionPlanItem> Items { get; set; } = new();

    public List<ProductionPlanImportRevision> Revisions { get; set; } = new();
}
