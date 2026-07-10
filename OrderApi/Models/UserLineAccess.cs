using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace OrderApi.Models;

public class UserLineAccess
{
    public int Id { get; set; }

    [Required]
    public int AppUserId { get; set; }

    [ForeignKey(nameof(AppUserId))]
    public AppUser? AppUser { get; set; }

    [Required]
    public int AppLineId { get; set; }

    [ForeignKey(nameof(AppLineId))]
    public AppLine? AppLine { get; set; }

    public bool CanView { get; set; } = true;

    public bool CanManage { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }
}
