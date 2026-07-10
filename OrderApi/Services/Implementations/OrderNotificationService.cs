using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using OrderApi.Authorization;
using OrderApi.Data;
using OrderApi.Dtos;
using OrderApi.Models;
using OrderApi.Realtime;
using OrderApi.Services.Common;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class OrderNotificationService : IOrderNotificationService
{
    private readonly AppDbContext _context;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IRealtimePublisher _realtimePublisher;
    private readonly ILogger<OrderNotificationService> _logger;

    public OrderNotificationService(
        AppDbContext context,
        IHttpContextAccessor httpContextAccessor,
        IRealtimePublisher realtimePublisher,
        ILogger<OrderNotificationService> logger)
    {
        _context = context;
        _httpContextAccessor = httpContextAccessor;
        _realtimePublisher = realtimePublisher;
        _logger = logger;
    }

    public async Task<ServiceResult<List<OrderNotificationResponseDto>>> GetMyNotificationsAsync(
        bool? unreadOnly,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        var authUserKey = ResolveAuthUserKey();
        if (string.IsNullOrWhiteSpace(authUserKey))
        {
            return new ServiceResult<List<OrderNotificationResponseDto>>(
                ServiceResultType.ValidationError,
                ErrorMessage: "User not found.");
        }

        if (!await IsActiveUserAsync(authUserKey, cancellationToken))
        {
            return new ServiceResult<List<OrderNotificationResponseDto>>(
                ServiceResultType.ValidationError,
                ErrorMessage: "User not found.");
        }

        var query = _context.OrderNotifications
            .AsNoTracking()
            .Where(x => x.RecipientAuthUserKey == authUserKey);

        query = await ApplyCurrentUserNotificationScopeAsync(query, authUserKey, cancellationToken);

        if (unreadOnly != false)
        {
            query = query.Where(x => !x.IsRead);
        }
        else
        {
            query = query.Where(x => x.IsRead);
        }

        var normalizedSearch = search?.Trim();
        if (!string.IsNullOrWhiteSpace(normalizedSearch))
        {
            var pattern = $"%{normalizedSearch}%";
            query = query.Where(x =>
                EF.Functions.ILike(x.OrderNo, pattern) ||
                EF.Functions.ILike(x.DeliveryBy, pattern) ||
                EF.Functions.ILike(x.ShipmentId, pattern) ||
                EF.Functions.ILike(x.LotNo ?? string.Empty, pattern) ||
                EF.Functions.ILike(x.MaterialDes, pattern) ||
                EF.Functions.ILike(x.Title, pattern) ||
                EF.Functions.ILike(x.Message, pattern) ||
                _context.OrderSubItemPrepareLots.Any(lot =>
                    lot.ShipmentId == x.ShipmentId &&
                    lot.LotNo == x.LotNo &&
                    lot.OrderSubItem != null &&
                    lot.OrderSubItem.OrderSubOrder != null &&
                    lot.OrderSubItem.OrderSubOrder.OrderId == x.OrderId &&
                    EF.Functions.ILike(lot.OrderSubItem.OrderSubOrder.SubOrderNo, pattern)));
        }

        var rows = await query
            .OrderByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.Id)
            .Select(x => new NotificationRow(
                x.Id,
                x.Type,
                x.OrderId,
                x.DeliveryBy,
                x.TransportMode,
                x.Order != null ? x.Order.IdDropoffStation : null,
                x.Order != null ? x.Order.DropoffStation : string.Empty,
                x.ShipmentId,
                x.LotNo,
                x.MaterialDes,
                x.Title,
                x.Message,
                x.ActionUrl,
                x.IsRead,
                x.CreatedAt,
                x.ReadAt))
            .ToListAsync(cancellationToken);

        var subOrderByNotificationKey = await GetSubOrderSnapshotsByNotificationKeyAsync(rows, cancellationToken);

        var data = rows
            .Select(x =>
            {
                subOrderByNotificationKey.TryGetValue(BuildNotificationLotKey(x.ShipmentId, x.OrderId ?? 0, x.LotNo), out var subOrder);

                return new OrderNotificationResponseDto
                {
                    Id = x.Id,
                    Type = x.Type,
                    DeliveryBy = x.DeliveryBy,
                    TransportMode = x.TransportMode,
                    SubOrderId = subOrder?.SubOrderId,
                    SubOrderNo = subOrder?.SubOrderNo ?? string.Empty,
                    IdDropoff = x.IdDropoff,
                    Dropoff = x.Dropoff,
                    ShipmentId = x.ShipmentId,
                    LotNo = x.LotNo,
                    LotQty = subOrderByNotificationKey.TryGetValue(BuildNotificationLotKey(x.ShipmentId, x.OrderId ?? 0, x.LotNo), out var lotSnapshot)
                        ? lotSnapshot.LotQty
                        : null,
                    MaterialDes = x.MaterialDes,
                    Title = x.Title,
                    Message = x.Message,
                    ActionUrl = x.ActionUrl,
                    IsRead = x.IsRead,
                    CreatedAt = x.CreatedAt,
                    ReadAt = x.ReadAt
                };
            })
            .ToList();

        return new ServiceResult<List<OrderNotificationResponseDto>>(
            ServiceResultType.Success,
            data);
    }

    public async Task<ServiceResult<int>> GetMyNotificationCountAsync(
        bool? unreadOnly = null,
        CancellationToken cancellationToken = default)
    {
        var authUserKey = ResolveAuthUserKey();
        if (string.IsNullOrWhiteSpace(authUserKey))
        {
            return new ServiceResult<int>(
                ServiceResultType.ValidationError,
                ErrorMessage: "User not found.");
        }

        if (!await IsActiveUserAsync(authUserKey, cancellationToken))
        {
            return new ServiceResult<int>(
                ServiceResultType.ValidationError,
                ErrorMessage: "User not found.");
        }

        var query = _context.OrderNotifications
            .AsNoTracking()
            .Where(x => x.RecipientAuthUserKey == authUserKey);

        query = await ApplyCurrentUserNotificationScopeAsync(query, authUserKey, cancellationToken);

        if (unreadOnly != false)
        {
            query = query.Where(x => !x.IsRead);
        }
        else
        {
            query = query.Where(x => x.IsRead);
        }

        var count = await query.CountAsync(cancellationToken);
        return new ServiceResult<int>(ServiceResultType.Success, count);
    }

    public async Task<ServiceResult> MarkAsReadAsync(int id, CancellationToken cancellationToken = default)
    {
        var authUserKey = ResolveAuthUserKey();
        if (string.IsNullOrWhiteSpace(authUserKey))
        {
            return new ServiceResult(ServiceResultType.ValidationError, "User not found.");
        }

        if (!await IsActiveUserAsync(authUserKey, cancellationToken))
        {
            return new ServiceResult(ServiceResultType.ValidationError, "User not found.");
        }

        var query = _context.OrderNotifications
            .Where(x => x.Id == id && x.RecipientAuthUserKey == authUserKey);

        var notification = await query.FirstOrDefaultAsync(cancellationToken);

        if (notification == null)
        {
            return new ServiceResult(ServiceResultType.NotFound, "Notification not found.");
        }

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            notification.ReadAt = DateTime.UtcNow;
            await _context.SaveChangesAsync(cancellationToken);

            await _realtimePublisher.PublishNotificationReadAsync(
                new NotificationReadRealtimeDto
                {
                    RecipientAuthUserKey = authUserKey,
                    NotificationId = notification.Id,
                    ShipmentId = notification.ShipmentId ?? string.Empty,
                    LotNos = string.IsNullOrWhiteSpace(notification.LotNo)
                        ? Array.Empty<string>()
                        : new[] { notification.LotNo },
                    AffectedCount = 1,
                    ReadAt = notification.ReadAt ?? DateTime.UtcNow
                },
                cancellationToken);
        }

        return new ServiceResult(ServiceResultType.Success);
    }

    public async Task<int> MarkShipmentLotsAsReadAsync(
        string shipmentId,
        IReadOnlyCollection<string> lotNos,
        CancellationToken cancellationToken = default)
    {
        var normalizedShipmentId = shipmentId?.Trim() ?? string.Empty;
        var normalizedLotNos = lotNos
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (string.IsNullOrWhiteSpace(normalizedShipmentId) || normalizedLotNos.Length == 0)
        {
            return 0;
        }

        var query = _context.OrderNotifications
            .Where(x =>
                !x.IsRead &&
                x.ShipmentId == normalizedShipmentId &&
                x.LotNo != null &&
                normalizedLotNos.Contains(x.LotNo));

        var notifications = await query.ToListAsync(cancellationToken);
        if (notifications.Count == 0)
        {
            return 0;
        }

        var readAt = DateTime.UtcNow;
        foreach (var notification in notifications)
        {
            notification.IsRead = true;
            notification.ReadAt = readAt;
        }

        await _context.SaveChangesAsync(cancellationToken);

        foreach (var recipientGroup in notifications.GroupBy(x => x.RecipientAuthUserKey, StringComparer.OrdinalIgnoreCase))
        {
            var recipientRows = recipientGroup.ToList();
            await _realtimePublisher.PublishNotificationReadAsync(
                new NotificationReadRealtimeDto
                {
                    RecipientAuthUserKey = recipientGroup.Key,
                    NotificationId = recipientRows[0].Id,
                    ShipmentId = normalizedShipmentId,
                    LotNos = recipientRows
                        .Select(x => x.LotNo)
                        .Where(x => !string.IsNullOrWhiteSpace(x))
                        .Select(x => x!)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToArray(),
                    AffectedCount = recipientRows.Count,
                    ReadAt = readAt
                },
                cancellationToken);
        }

        return notifications.Count;
    }

    public async Task<int> CreateLotArrivedNotificationsAsync(
        string shipmentId,
        IReadOnlyCollection<OrderSubItemPrepareLot> prepareLots,
        CancellationToken cancellationToken = default)
    {
        var seeds = prepareLots
            .Where(x => x?.OrderSubItem?.OrderSubOrder != null)
            .Where(x => !string.IsNullOrWhiteSpace(x!.LotNo))
            .Select(x => new LotArrivedNotificationSeed(
                x!.OrderSubItem!.OrderSubOrder!.OrderId,
                x.LotNo!,
                x.DeliveryBy,
                x.OrderSubItem.OrderSubOrder.LocationType,
                x.OrderSubItem.OrderSubOrder.TransportMode))
            .ToList();

        return await CreateLotArrivedNotificationsCoreAsync(shipmentId, seeds, cancellationToken);
    }

    private async Task<int> CreateLotArrivedNotificationsCoreAsync(
        string shipmentId,
        IReadOnlyCollection<LotArrivedNotificationSeed> prepareLots,
        CancellationToken cancellationToken)
    {
        var normalizedShipmentId = shipmentId?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedShipmentId) || prepareLots.Count == 0)
        {
            return 0;
        }

        var orderIds = prepareLots
            .Select(x => x.OrderId)
            .Distinct()
            .ToList();

        var orders = await _context.Orders
            .AsNoTracking()
            .Where(x => orderIds.Contains(x.Id))
            .Select(x => new
            {
                x.Id,
                x.OrderNo,
                x.CreatedByAuthUserKey,
                x.Line,
                x.DropoffStation,
                MaterialNo = x.OrderItems
                    .OrderBy(i => i.Id)
                    .Select(i => i.MaterialNo)
                    .FirstOrDefault(),
                MaterialDes = x.OrderItems
                    .OrderBy(i => i.Id)
                    .Select(i => i.MaterialDes)
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        if (orders.Count == 0)
        {
            return 0;
        }

        var orderSnapshots = orders
            .Select(x => new OrderNotificationOrderSnapshot(
                x.Id,
                x.OrderNo,
                x.CreatedByAuthUserKey ?? string.Empty,
                x.Line,
                x.DropoffStation,
                x.MaterialNo ?? string.Empty,
                x.MaterialDes ?? string.Empty))
            .ToDictionary(x => x.OrderId);

        var recipients = await GetNotificationRecipientsAsync(cancellationToken);

        if (recipients.Count == 0)
        {
            _logger.LogInformation(
                "No notification recipients found for shipment {ShipmentId} and orders {OrderIds}.",
                normalizedShipmentId,
                string.Join(", ", orderIds));
            return 0;
        }

        var adminRecipients = recipients
            .Where(x => AccessRoles.IsAdmin(x.RoleName))
            .ToList();
        var wipOperatorLineScopedKeys = await GetWipOperatorLineScopedAuthUserKeysAsync(cancellationToken);
        var productionSupervisorLineMap = await GetProductionSupervisorLineMapAsync(cancellationToken);
        var recipientsByAuthUserKey = recipients
            .GroupBy(x => x.AuthUserKey.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.First(),
                StringComparer.OrdinalIgnoreCase);

        var candidateRows = new List<OrderNotification>();
        foreach (var lot in prepareLots)
        {
            if (!orderSnapshots.TryGetValue(lot.OrderId, out var order))
            {
                continue;
            }

            var lotNo = lot.LotNo.Trim();
            var deliveryBy = string.IsNullOrWhiteSpace(lot.DeliveryBy) ? string.Empty : lot.DeliveryBy.Trim();
            var transportMode = OrderApi.Domain.TransportMode.Normalize(lot.TransportMode);
            var message = string.IsNullOrWhiteSpace(order.MaterialDes)
                ? order.OrderNo
                : $"{order.OrderNo}  {order.MaterialDes}";

            var lotRecipients = GetLotArrivedRecipients(
                lot,
                order,
                recipientsByAuthUserKey,
                adminRecipients,
                wipOperatorLineScopedKeys,
                productionSupervisorLineMap);

            foreach (var recipient in lotRecipients)
            {
                candidateRows.Add(new OrderNotification
                {
                    Type = "LOT_ARRIVED",
                    RecipientAuthUserKey = recipient.AuthUserKey,
                    RecipientDisplayName = recipient.DisplayName,
                    OrderId = order.OrderId,
                    OrderNo = order.OrderNo,
                    Line = order.Line,
                    DeliveryBy = deliveryBy,
                    TransportMode = transportMode,
                    ShipmentId = normalizedShipmentId,
                    LotNo = lotNo,
                    MaterialNo = order.MaterialNo,
                    MaterialDes = order.MaterialDes,
                    Title = deliveryBy,
                    Message = message,
                    ActionUrl = $"/orders/{order.OrderId}",
                    DedupeKey = BuildDedupeKey(normalizedShipmentId, order.OrderId, lotNo)
                });
            }
        }

        if (candidateRows.Count == 0)
        {
            return 0;
        }

        var recipientKeys = candidateRows
            .Select(x => x.RecipientAuthUserKey)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var dedupeKeys = candidateRows
            .Select(x => x.DedupeKey)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var existingKeys = await _context.OrderNotifications
            .AsNoTracking()
            .Where(x => recipientKeys.Contains(x.RecipientAuthUserKey) && dedupeKeys.Contains(x.DedupeKey))
            .Select(x => new { x.RecipientAuthUserKey, x.DedupeKey })
            .ToListAsync(cancellationToken);

        var existingSet = existingKeys
            .Select(x => BuildRecipientDedupeKey(x.RecipientAuthUserKey, x.DedupeKey))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var rowsToInsert = candidateRows
            .Where(x => !existingSet.Contains(BuildRecipientDedupeKey(x.RecipientAuthUserKey, x.DedupeKey)))
            .ToList();

        if (rowsToInsert.Count == 0)
        {
            return 0;
        }

        _context.OrderNotifications.AddRange(rowsToInsert);
        await _context.SaveChangesAsync(cancellationToken);

        foreach (var recipientGroup in rowsToInsert.GroupBy(x => x.RecipientAuthUserKey, StringComparer.OrdinalIgnoreCase))
        {
            var recipientRows = recipientGroup.ToList();
            await _realtimePublisher.PublishNotificationCreatedAsync(
                new NotificationCreatedRealtimeDto
                {
                    RecipientAuthUserKey = recipientGroup.Key,
                    ShipmentId = normalizedShipmentId,
                    LotNos = recipientRows
                        .Select(x => x.LotNo)
                        .Where(x => !string.IsNullOrWhiteSpace(x))
                        .Select(x => x!)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToArray(),
                    CreatedCount = recipientRows.Count,
                    CreatedAt = DateTime.UtcNow
                },
                cancellationToken);
        }

        return rowsToInsert.Count;
    }

    private async Task<Dictionary<string, SubOrderNotificationSnapshot>> GetSubOrderSnapshotsByNotificationKeyAsync(
        IReadOnlyCollection<NotificationRow> notifications,
        CancellationToken cancellationToken)
    {
        var shipmentIds = notifications
            .Select(x => x.ShipmentId)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var lotNos = notifications
            .Select(x => x.LotNo)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (shipmentIds.Count == 0 || lotNos.Count == 0)
        {
            return new Dictionary<string, SubOrderNotificationSnapshot>(StringComparer.OrdinalIgnoreCase);
        }

        var rows = await _context.OrderSubItemPrepareLots
            .AsNoTracking()
            .Where(x =>
                x.ShipmentId != null &&
                shipmentIds.Contains(x.ShipmentId) &&
                lotNos.Contains(x.LotNo) &&
                x.OrderSubItem != null &&
                x.OrderSubItem.OrderSubOrder != null)
            .Select(x => new
            {
                x.ShipmentId,
                x.LotNo,
                x.Qty,
                OrderId = x.OrderSubItem!.OrderSubOrder!.OrderId,
                SubOrderId = x.OrderSubItem!.OrderSubOrderId,
                x.OrderSubItem.OrderSubOrder!.SubOrderNo
            })
            .ToListAsync(cancellationToken);

        return rows
            .GroupBy(x => BuildNotificationLotKey(x.ShipmentId ?? string.Empty, x.OrderId, x.LotNo), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g =>
                {
                    var first = g.First();
                    return new SubOrderNotificationSnapshot(first.SubOrderId, first.SubOrderNo, first.Qty);
                },
                StringComparer.OrdinalIgnoreCase);
    }

    private async Task<List<OrderNotificationRecipientSnapshot>> GetNotificationRecipientsAsync(
        CancellationToken cancellationToken)
    {
        var users = await _context.AppUsers
            .AsNoTracking()
            .Include(x => x.Department)
            .Where(x => x.IsActive)
            .ToListAsync(cancellationToken);

        var recipients = new List<OrderNotificationRecipientSnapshot>();
        foreach (var user in users)
        {
            var snapshot = new OrderNotificationRecipientSnapshot(
                user.AuthUserKey,
                user.DisplayName,
                user.RoleName,
                user.Department != null ? user.Department.DepartmentName : string.Empty,
                []);

            if (string.IsNullOrWhiteSpace(snapshot.AuthUserKey))
            {
                continue;
            }

            recipients.Add(snapshot);
        }

        return recipients
            .GroupBy(x => x.AuthUserKey.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();
    }

    private async Task<bool> IsActiveUserAsync(
        string authUserKey,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(authUserKey))
        {
            return false;
        }

        return await _context.AppUsers
            .AsNoTracking()
            .AnyAsync(x => x.AuthUserKey == authUserKey && x.IsActive, cancellationToken);
    }

    private async Task<IQueryable<OrderNotification>> ApplyCurrentUserNotificationScopeAsync(
        IQueryable<OrderNotification> query,
        string authUserKey,
        CancellationToken cancellationToken)
    {
        var profile = await _context.AppUsers
            .AsNoTracking()
            .Include(x => x.Department)
            .FirstOrDefaultAsync(x => x.AuthUserKey == authUserKey && x.IsActive, cancellationToken);

        if (!AccessRoles.IsSupervisorInDepartment(profile, "Production"))
        {
            return query;
        }

        var accessibleLineKeys = await GetProductionSupervisorLineKeysAsync(authUserKey, cancellationToken);
        return query.Where(notification =>
            notification.Type != "LOT_ARRIVED" ||
            (
                notification.OrderId.HasValue &&
                notification.Order != null &&
                (
                    notification.Order.CreatedByAuthUserKey == authUserKey ||
                    accessibleLineKeys.Contains(notification.Order.DropoffStation.ToUpper()) ||
                    accessibleLineKeys.Contains(
                        notification.Order.DropoffStation.ToUpper()
                            .Replace("LINE-", string.Empty)
                            .Replace("LINE_", string.Empty)
                            .Replace("LINE ", string.Empty))
                ) &&
                _context.OrderSubItemPrepareLots.Any(lot =>
                    lot.ShipmentId == notification.ShipmentId &&
                    lot.LotNo == notification.LotNo &&
                    lot.OrderSubItem != null &&
                    lot.OrderSubItem.OrderSubOrder != null &&
                    lot.OrderSubItem.OrderSubOrder.OrderId == notification.OrderId.Value &&
                    (
                        lot.OrderSubItem.OrderSubOrder.LocationType.ToUpper() == "WIP" ||
                        lot.OrderSubItem.OrderSubOrder.LocationType.ToUpper() == LocationTypeMapper.WorkInProcess
                    ))
            ));
    }

    private async Task<string[]> GetProductionSupervisorLineKeysAsync(
        string authUserKey,
        CancellationToken cancellationToken)
    {
        var lineNames = await (
            from access in _context.UserLineAccesses.AsNoTracking()
            join user in _context.AppUsers.AsNoTracking()
                on access.AppUserId equals user.Id
            join line in _context.AppLines.AsNoTracking()
                on access.AppLineId equals line.Id
            where access.CanView &&
                  user.IsActive &&
                  user.AuthUserKey == authUserKey
            select line.LineName)
            .ToListAsync(cancellationToken);

        return lineNames
            .Select(NormalizeLineKey)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private string? ResolveAuthUserKey()
    {
        var user = _httpContextAccessor.HttpContext?.User;
        if (user?.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        return GetFirstClaimValue(user,
            ClaimTypes.NameIdentifier,
            "sub",
            "preferred_username",
            "unique_name",
            ClaimTypes.Name,
            "name");
    }

    private static string BuildDedupeKey(string shipmentId, int orderId, string lotNo)
    {
        return $"LOT_ARRIVED:{shipmentId.Trim().ToUpperInvariant()}:{orderId}:{lotNo.Trim().ToUpperInvariant()}";
    }

    private static string BuildRecipientDedupeKey(string recipientAuthUserKey, string dedupeKey)
    {
        return $"{recipientAuthUserKey.Trim().ToLowerInvariant()}|{dedupeKey.Trim().ToLowerInvariant()}";
    }

    private static string BuildNotificationLotKey(string shipmentId, int orderId, string? lotNo)
    {
        return $"{shipmentId.Trim().ToUpperInvariant()}|{orderId}|{(lotNo ?? string.Empty).Trim().ToUpperInvariant()}";
    }

    private static List<OrderNotificationRecipientSnapshot> GetLotArrivedRecipients(
        LotArrivedNotificationSeed lot,
        OrderNotificationOrderSnapshot order,
        IReadOnlyDictionary<string, OrderNotificationRecipientSnapshot> recipientsByAuthUserKey,
        IReadOnlyCollection<OrderNotificationRecipientSnapshot> adminRecipients,
        IReadOnlyCollection<string> wipOperatorLineScopedKeys,
        IReadOnlyDictionary<string, HashSet<string>> productionSupervisorLineMap)
    {
        var recipients = new List<OrderNotificationRecipientSnapshot>(adminRecipients);

        var isWorkInProcess = OrderPermissionRules.IsWipLocationType(lot.LocationType);
        if (isWorkInProcess)
        {
            if (!string.IsNullOrWhiteSpace(order.CreatedByAuthUserKey) &&
                recipientsByAuthUserKey.TryGetValue(order.CreatedByAuthUserKey, out var creator))
            {
                recipients.Add(creator);
            }

            var normalizedDropoffStation = NormalizeLineKey(order.DropoffStation);
            if (!string.IsNullOrWhiteSpace(normalizedDropoffStation))
            {
                foreach (var recipient in productionSupervisorLineMap.Where(x => x.Value.Contains(normalizedDropoffStation)))
                {
                    if (recipientsByAuthUserKey.TryGetValue(recipient.Key, out var supervisor))
                    {
                        recipients.Add(supervisor);
                    }
                }
            }
        }
        else
        {
            recipients.AddRange(recipientsByAuthUserKey.Values.Where(recipient =>
                IsWipOperatorWithoutLineScope(recipient, wipOperatorLineScopedKeys)));
        }

        return recipients
            .GroupBy(x => x.AuthUserKey.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();
    }

    private async Task<Dictionary<string, HashSet<string>>> GetProductionSupervisorLineMapAsync(
        CancellationToken cancellationToken)
    {
        var rows = await (
            from access in _context.UserLineAccesses.AsNoTracking()
            join user in _context.AppUsers.AsNoTracking()
                on access.AppUserId equals user.Id
            join line in _context.AppLines.AsNoTracking()
                on access.AppLineId equals line.Id
            join department in _context.AppDepartments.AsNoTracking()
                on user.DepartmentId equals department.Id into departments
            from department in departments.DefaultIfEmpty()
            where access.CanView &&
                  user.IsActive
            select new
            {
                user.AuthUserKey,
                user.RoleName,
                DepartmentName = department != null ? department.DepartmentName : string.Empty,
                line.LineName
            })
            .ToListAsync(cancellationToken);

        return rows
            .Where(x =>
                !string.IsNullOrWhiteSpace(x.AuthUserKey) &&
                AccessRoles.IsSupervisorInDepartment(x.RoleName, x.DepartmentName, "Production"))
            .GroupBy(x => x.AuthUserKey.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.Select(x => NormalizeLineKey(x.LineName))
                    .Where(line => !string.IsNullOrWhiteSpace(line))
                    .ToHashSet(StringComparer.OrdinalIgnoreCase),
                StringComparer.OrdinalIgnoreCase);
    }

    private async Task<HashSet<string>> GetWipOperatorLineScopedAuthUserKeysAsync(
        CancellationToken cancellationToken)
    {
        var rows = await (
            from access in _context.UserLineAccesses.AsNoTracking()
            join user in _context.AppUsers.AsNoTracking()
                on access.AppUserId equals user.Id
            join line in _context.AppLines.AsNoTracking()
                on access.AppLineId equals line.Id
            join department in _context.AppDepartments.AsNoTracking()
                on user.DepartmentId equals department.Id into departments
            from department in departments.DefaultIfEmpty()
            where access.CanView &&
                  user.IsActive
            select new
            {
                user.AuthUserKey,
                user.RoleName,
                DepartmentName = department != null ? department.DepartmentName : string.Empty
            })
            .ToListAsync(cancellationToken);

        return rows
            .Where(x =>
                !string.IsNullOrWhiteSpace(x.AuthUserKey) &&
                AccessRoles.IsOperatorInDepartment(x.RoleName, x.DepartmentName, "WIP"))
            .Select(x => x.AuthUserKey.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsWipOperatorWithoutLineScope(
        OrderNotificationRecipientSnapshot recipient,
        IReadOnlyCollection<string> lineScopedAuthUserKeys)
    {
        return AccessRoles.IsOperatorInDepartment(recipient.RoleName, recipient.DepartmentName, "WIP") &&
               !lineScopedAuthUserKeys.Contains(recipient.AuthUserKey.Trim());
    }

    private static string NormalizeLineKey(string? value)
    {
        return LineNameNormalizer.NormalizeKey(value);
    }

    private static string? GetFirstClaimValue(ClaimsPrincipal user, params string[] claimTypes)
    {
        foreach (var claimType in claimTypes)
        {
            var value = user.FindFirst(claimType)?.Value;
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return null;
    }

    private static string NormalizeLocationTypeKey(string? value)
    {
        return LocationTypeMapper.ToPermissionKey(value);
    }

    private sealed record LotArrivedNotificationSeed(
        int OrderId,
        string LotNo,
        string? DeliveryBy,
        string? LocationType,
        string? TransportMode);

    private sealed record NotificationRow(
        int Id,
        string Type,
        int? OrderId,
        string DeliveryBy,
        string TransportMode,
        int? IdDropoff,
        string Dropoff,
        string ShipmentId,
        string? LotNo,
        string MaterialDes,
        string Title,
        string Message,
        string? ActionUrl,
        bool IsRead,
        DateTime CreatedAt,
        DateTime? ReadAt);

    private sealed record SubOrderNotificationSnapshot(
        int SubOrderId,
        string SubOrderNo,
        decimal LotQty);

    private sealed record OrderNotificationOrderSnapshot(
        int OrderId,
        string OrderNo,
        string CreatedByAuthUserKey,
        string Line,
        string DropoffStation,
        string MaterialNo,
        string MaterialDes);

    private sealed record OrderNotificationRecipientSnapshot(
        string AuthUserKey,
        string DisplayName,
        string RoleName,
        string DepartmentName,
        IReadOnlyCollection<string> LineScopes);
}
