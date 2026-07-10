using System.ComponentModel.DataAnnotations;

namespace OrderApi.Models;

public class OrderWorkSegment
{
    public long Id { get; set; }

    public DateOnly SegmentDate { get; set; }

    [Required]
    public string RoleGroup { get; set; } = string.Empty;

    [Required]
    public string MetricType { get; set; } = string.Empty;

    public int OrderId { get; set; }

    public int? SubOrderId { get; set; }

    public string? ShipmentId { get; set; }

    public string UserAuthUserKey { get; set; } = string.Empty;

    public string UserDisplayName { get; set; } = string.Empty;

    public string RoleName { get; set; } = string.Empty;

    public string DepartmentName { get; set; } = string.Empty;

    public DateTime StartedAt { get; set; }

    public DateTime? FinishedAt { get; set; }

    public DateTime? DueAt { get; set; }

    public string Status { get; set; } = string.Empty;

    public int? DurationSeconds { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
