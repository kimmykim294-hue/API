using OrderApi.Authorization;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class CurrentUserPermissionService : ICurrentUserPermissionService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserPermissionService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public bool HasPermission(string permissionKey)
    {
        return PermissionClaims.HasPermission(_httpContextAccessor.HttpContext?.User, permissionKey);
    }

    public IReadOnlyCollection<string> GetPermissions()
    {
        return PermissionClaims.GetPermissions(_httpContextAccessor.HttpContext?.User);
    }
}
