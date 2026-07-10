using System.ComponentModel.DataAnnotations;

namespace OrderApi.Models;

public class PermissionScopeRequest
{
    public int Id { get; set; }

    [Required]
    public string RequestedByAuthUserKey { get; set; } = string.Empty;

    [Required]
    public string RequestedByDisplayName { get; set; } = string.Empty;

    [Required]
    public string RequestedByRoleName { get; set; } = string.Empty;

    [Required]
    public string RequestedLinesJson { get; set; } = "[]";

    public string? Reason { get; set; }

    [Required]
    public string Status { get; set; } = string.Empty;

    public string? ReviewedByAuthUserKey { get; set; }

    public string? ReviewedByDisplayName { get; set; }

    public string? ReviewedByRoleName { get; set; }

    public string? ReviewNote { get; set; }

    public DateTime? ReviewedAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }
}

public static class PermissionScopeRequestStatus
{
    public const string Pending = "Pending";
    public const string Approved = "Approved";
    public const string Rejected = "Rejected";
}
