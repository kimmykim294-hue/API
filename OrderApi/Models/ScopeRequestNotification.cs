using System.ComponentModel.DataAnnotations;

namespace OrderApi.Models;

public class ScopeRequestNotification
{
    public int Id { get; set; }

    [Required]
    public string Type { get; set; } = string.Empty;

    [Required]
    public string RecipientAuthUserKey { get; set; } = string.Empty;

    public int? RecipientUserId { get; set; }

    public string RecipientDisplayName { get; set; } = string.Empty;

    public int? ScopeRequestId { get; set; }

    [Required]
    public string Title { get; set; } = string.Empty;

    [Required]
    public string Message { get; set; } = string.Empty;

    public string? ActionUrl { get; set; }

    [Required]
    public string DedupeKey { get; set; } = string.Empty;

    public bool IsRead { get; set; }

    public DateTime? ReadAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
