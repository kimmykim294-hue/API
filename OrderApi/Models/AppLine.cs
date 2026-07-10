using System.ComponentModel.DataAnnotations;

namespace OrderApi.Models;

public class AppLine
{
    public int Id { get; set; }

    public string LineName { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    public List<UserLineAccess> UserAccesses { get; set; } = new();
}
