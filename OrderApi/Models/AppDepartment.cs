using System.ComponentModel.DataAnnotations;

namespace OrderApi.Models;

public class AppDepartment
{
    public int Id { get; set; }

    [Required]
    public string DepartmentName { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    public List<AppUser> Users { get; set; } = new();
}
