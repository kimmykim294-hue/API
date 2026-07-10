using OrderApi.Dtos;

namespace OrderApi.Services.Interfaces;

public interface IPermissionScopeRequestService
{
    Task<PermissionScopeRequestResponseDto> CreateAsync(
        CreatePermissionScopeRequestDto dto,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PermissionScopeRequestResponseDto>> ListMineAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PermissionScopeRequestResponseDto>> ListPendingAsync(
        CancellationToken cancellationToken = default);

    Task<PermissionScopeRequestResponseDto?> GetAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<PermissionScopeRequestResponseDto> ApproveAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<PermissionScopeRequestResponseDto> RejectAsync(
        int id,
        string? reason,
        CancellationToken cancellationToken = default);
}
