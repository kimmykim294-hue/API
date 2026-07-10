using System.ComponentModel.DataAnnotations;

namespace OrderApi.Models;

public class AppUser
{
    public int Id { get; set; }

    [Required]
    public string AuthUserKey { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string RoleName { get; set; } = string.Empty;

    public int? DepartmentId { get; set; }

    public AppDepartment? Department { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    public List<UserLineAccess> LineAccesses { get; set; } = new();
}
