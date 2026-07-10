namespace OrderApi.Services.Interfaces;

public interface ICurrentUserPermissionService
{
    bool HasPermission(string permissionKey);
    IReadOnlyCollection<string> GetPermissions();
}
