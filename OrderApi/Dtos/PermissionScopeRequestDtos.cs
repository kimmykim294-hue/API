namespace OrderApi.Dtos;

public class PermissionScopeRequestResponseDto
{
    public int Id { get; set; }
    public string RequestedByAuthUserKey { get; set; } = string.Empty;
    public string RequestedByDisplayName { get; set; } = string.Empty;
    public string RequestedByRoleName { get; set; } = string.Empty;
    public List<string> RequestedLines { get; set; } = [];
    public string? Reason { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? ReviewedByAuthUserKey { get; set; }
    public string? ReviewedByDisplayName { get; set; }
    public string? ReviewedByRoleName { get; set; }
    public string? ReviewNote { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public class CreatePermissionScopeRequestDto
{
    public List<string> Lines { get; set; } = [];
    public string? Reason { get; set; }
}

public class ReviewPermissionScopeRequestDto
{
    public string? Reason { get; set; }
}
