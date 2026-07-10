namespace OrderApi.Services.Interfaces;

public interface IAccessPolicyService
{
    Task<bool> IsScopeBypassedAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyCollection<string>> GetAccessibleDropoffStationsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyCollection<string>> GetAccessibleOrderLinesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyCollection<string>> GetAccessibleSubOrderLocationTypesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyCollection<string>> GetOrderCreationLocationTypesAsync(CancellationToken cancellationToken = default);
    Task<string?> GetCurrentUserAuthUserKeyAsync(CancellationToken cancellationToken = default);
    Task<bool> CanViewAllOrdersAsync(CancellationToken cancellationToken = default);
    Task<bool> CanViewProductionPlansAsync(CancellationToken cancellationToken = default);
    Task<bool> CanUpdateProductionPlansAsync(CancellationToken cancellationToken = default);
    Task<bool> CanViewOrdersByResponsibleLinesAsync(CancellationToken cancellationToken = default);
    Task<bool> ShouldRestrictOrdersToCreatedByCurrentUserAsync(CancellationToken cancellationToken = default);
    Task<bool> CanViewOrderAsync(string dropoffStation, CancellationToken cancellationToken = default);
    Task<bool> CanCreateOrderAsync(string dropoffStation, DateTime? timeToUse = null, CancellationToken cancellationToken = default);
    Task<CreateOrderPolicyResult> GetCreateOrderPolicyResultAsync(string dropoffStation, DateTime? timeToUse = null, CancellationToken cancellationToken = default);
    Task<bool> CanConfirmOrderAsync(CancellationToken cancellationToken = default);
    Task<bool> CanSubmitPreparingAsync(CancellationToken cancellationToken = default);
    Task<bool> CanConfirmSubOrderAsync(string locationType, CancellationToken cancellationToken = default);
    Task<bool> CanSubmitSubOrderAsync(string locationType, CancellationToken cancellationToken = default);
    Task<bool> CanCancelOrderAsync(CancellationToken cancellationToken = default);
    Task<bool> CanManageWorkOrderLineAsync(string line, CancellationToken cancellationToken = default);
}

public sealed record CreateOrderPolicyResult(bool IsAllowed, string? ErrorMessage)
{
    public static CreateOrderPolicyResult Allowed() => new(true, null);

    public static CreateOrderPolicyResult Denied(string errorMessage) => new(false, errorMessage);
}
