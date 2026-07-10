using System.ComponentModel.DataAnnotations;

namespace OrderApi.Models;

public class UserActivityState
{
    [Key]
    public string AuthUserKey { get; set; } = string.Empty;

    public string TokenId { get; set; } = string.Empty;

    public DateTime LastActivityAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}
