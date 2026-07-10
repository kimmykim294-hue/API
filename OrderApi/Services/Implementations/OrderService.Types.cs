using OrderApi.Dtos;
using OrderApi.Models;
using OrderApi.Services.Common;

namespace OrderApi.Services.Implementations;

public partial class OrderService
{
    private sealed record OrderSubItemAllocation(
        int OrderItemId,
        string MaterialNo,
        string MaterialDes,
        string Unit,
        string LocationType,
        decimal Qty);

    private sealed class OrderSubStockRow
    {
        public OrderSubStockRow(
            string partNo,
            string? lotNo,
            string? sourceLocation,
            string locationType,
            decimal availableQty)
        {
            PartNo = partNo;
            LotNo = lotNo;
            SourceLocation = sourceLocation;
            LocationType = locationType;
            AvailableQty = availableQty;
        }

        public string PartNo { get; }
        public string? LotNo { get; }
        public string? SourceLocation { get; }
        public string LocationType { get; }
        public decimal AvailableQty { get; set; }
    }

    private sealed class AuthenticatedOrderUser
    {
        public int? UserId { get; set; }
        public string AuthUserKey { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
    }

    private sealed record OrderStepLogActorSnapshot(
        string RoleName,
        string DepartmentName);

    private enum OrderScopeMode
    {
        Default,
        AccessibleOrderLines,
        CreatedByCurrentUser
    }

    private sealed record CreateOrderIdempotencyStartResult(
        OrderCreateIdempotency? Record,
        ServiceResult<CreateOrderResponseDto>? Result);
}
