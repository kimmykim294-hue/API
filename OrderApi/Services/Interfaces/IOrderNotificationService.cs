using OrderApi.Dtos;
using OrderApi.Models;
using OrderApi.Services.Common;

namespace OrderApi.Services.Interfaces;

public interface IOrderNotificationService
{
    Task<ServiceResult<List<OrderNotificationResponseDto>>> GetMyNotificationsAsync(
        bool? unreadOnly,
        string? search = null,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<int>> GetMyNotificationCountAsync(
        bool? unreadOnly = null,
        CancellationToken cancellationToken = default);

    Task<ServiceResult> MarkAsReadAsync(int id, CancellationToken cancellationToken = default);

    Task<int> MarkShipmentLotsAsReadAsync(
        string shipmentId,
        IReadOnlyCollection<string> lotNos,
        CancellationToken cancellationToken = default);

    Task<int> CreateLotArrivedNotificationsAsync(
        string shipmentId,
        IReadOnlyCollection<OrderSubItemPrepareLot> prepareLots,
        CancellationToken cancellationToken = default);
}
