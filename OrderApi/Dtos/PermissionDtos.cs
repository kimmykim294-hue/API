
namespace OrderApi.Dtos;

public class PermissionUserResponseDto
{
    public int Id { get; set; }
    public string AuthUserKey { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string RoleName { get; set; } = string.Empty;
    public string? ScopeRequestStatus { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public List<PermissionUserLineAccessDto> LineAccesses { get; set; } = [];
}

public class PermissionUserLineAccessDto
{
    public int LineId { get; set; }
    public string LineName { get; set; } = string.Empty;
    public bool CanView { get; set; }
    public bool CanManage { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public class PermissionLineResponseDto
{
    public int Id { get; set; }
    public string LineName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public class UpsertPermissionUserDto
{
    public string AuthUserKey { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string RoleName { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public class UpsertPermissionLineDto
{
    public string LineName { get; set; } = string.Empty;
}

public class UpsertUserLineAccessDto
{
    public bool CanView { get; set; } = true;
    public bool CanManage { get; set; }
}
