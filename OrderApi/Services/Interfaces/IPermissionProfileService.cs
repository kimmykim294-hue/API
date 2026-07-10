using OrderApi.Dtos;

namespace OrderApi.Services.Interfaces;

public interface IPermissionProfileService
{
    Task<PermissionUserResponseDto> SyncProfileAsync(
        string authUserKey,
        string displayName,
        string roleName,
        CancellationToken cancellationToken = default);

    Task<PermissionUserResponseDto?> GetProfileAsync(
        string authUserKey,
        CancellationToken cancellationToken = default);

    Task<List<PermissionUserLineAccessDto>> GetLineAccessesAsync(
        string authUserKey,
        CancellationToken cancellationToken = default);
}
