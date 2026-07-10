using System.ComponentModel.DataAnnotations;

namespace OrderApi.Models;

public class OrderCreateIdempotency
{
    public int Id { get; set; }

    [Required]
    public string RequesterKey { get; set; } = string.Empty;

    [Required]
    public string IdempotencyKey { get; set; } = string.Empty;

    [Required]
    public string RequestHash { get; set; } = string.Empty;

    [Required]
    public string Status { get; set; } = string.Empty;

    public int? OrderId { get; set; }

    public string? ErrorMessage { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
