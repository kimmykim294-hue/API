using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Security.Claims;
using OrderApi.Authorization;
using OrderApi.Data;
using OrderApi.Domain;
using OrderApi.Dtos;
using OrderApi.Models;
using OrderApi.Services.External.Warehouse;
using OrderApi.Services.Interfaces;
using OrderApi.Services.Common;

namespace OrderApi.Services.Implementations;

public class OrderItemShipmentService : IOrderItemShipmentService
{
    private readonly AppDbContext _context;
    private readonly IOrderReadModelDirtyQueueService _orderReadModelDirtyQueueService;
    private readonly IOrderReadModelRefreshService _orderReadModelRefreshService;
    private readonly IOrderLotStateSyncService _orderLotStateSyncService;
    private readonly IOrderNotificationService _orderNotificationService;
    private readonly IWarehouseStockService _warehouseStockService;
    private readonly IWarehouseApiClient _warehouseApiClient;
    private readonly IUserLineScopeService _userLineScopeService;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<OrderItemShipmentService> _logger;

    public OrderItemShipmentService(
        AppDbContext context,
        IOrderReadModelDirtyQueueService orderReadModelDirtyQueueService,
        IOrderReadModelRefreshService orderReadModelRefreshService,
        IOrderLotStateSyncService orderLotStateSyncService,
        IOrderNotificationService orderNotificationService,
        IWarehouseStockService warehouseStockService,
        IWarehouseApiClient warehouseApiClient,
        IUserLineScopeService userLineScopeService,
        IHttpContextAccessor httpContextAccessor,
        ILogger<OrderItemShipmentService> logger)
    {
        _context = context;
        _orderReadModelDirtyQueueService = orderReadModelDirtyQueueService;
        _orderReadModelRefreshService = orderReadModelRefreshService;
        _orderLotStateSyncService = orderLotStateSyncService;
        _orderNotificationService = orderNotificationService;
        _warehouseStockService = warehouseStockService;
        _warehouseApiClient = warehouseApiClient;
        _userLineScopeService = userLineScopeService;
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
    }

    public async Task<ServiceResult<CreateShipmentLotsResponseDto>> CreateShipmentLotsAsync(CreateShipmentLotsDto dto)
    {
        var currentUser = GetCurrentUserFromToken();
        if (!currentUser.IsSuccess)
        {
            return new ServiceResult<CreateShipmentLotsResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: currentUser.ErrorMessage);
        }

        var authenticatedUser = currentUser.Data!;

        var shipmentId = dto.ShipmentId?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(shipmentId))
        {
            return new ServiceResult<CreateShipmentLotsResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "ShipmentId is required.");
        }

        var lotNos = NormalizeLotNos(dto.Lots.Select(x => x.LotNo));
        if (lotNos.Count == 0)
        {
            return new ServiceResult<CreateShipmentLotsResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "Lots is required.");
        }

        var prepareLots = await _context.OrderSubItemPrepareLots
            .Include(x => x.OrderSubItem!)
                .ThenInclude(x => x.OrderSubOrder!)
                    .ThenInclude(x => x.Order!)
            .Where(x => lotNos.Contains(x.LotNo))
            .ToListAsync();

        var selectedPrepareLotsResult = SelectSinglePrepareLotPerLotNo(prepareLots, lotNos);
        if (!selectedPrepareLotsResult.IsSuccess)
        {
            return new ServiceResult<CreateShipmentLotsResponseDto>(
                selectedPrepareLotsResult.Type,
                ErrorMessage: selectedPrepareLotsResult.ErrorMessage);
        }

        var selectedPrepareLots = selectedPrepareLotsResult.Data!;
        var invalidLots = selectedPrepareLots
            .Where(lot => !CanCreateShipmentForLot(lot))
            .Select(lot => lot.LotNo)
            .Where(lotNo => !string.IsNullOrWhiteSpace(lotNo))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (invalidLots.Count > 0)
        {
            return new ServiceResult<CreateShipmentLotsResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: $"Lots cannot be added to shipment because they already have ShipmentId or are not ORDER_PLACED/PENDING: {string.Join(", ", invalidLots)}.");
        }

        var deliveryBy = string.IsNullOrWhiteSpace(dto.DeliveryBy)
            ? authenticatedUser.UserName
            : dto.DeliveryBy.Trim();
        var shipmentAt = DateTime.UtcNow;
        foreach (var lot in selectedPrepareLots)
        {
            lot.ShipmentId = shipmentId;
            lot.ShipmentAt = shipmentAt;
            lot.DeliveryBy = deliveryBy;
            lot.Status = PrepareLotStatus.Picked;

            var parentSubOrder = lot.OrderSubItem?.OrderSubOrder;
            if (parentSubOrder != null && !parentSubOrder.ShipmentAt.HasValue)
            {
                parentSubOrder.ShipmentAt = shipmentAt;
            }
            if (parentSubOrder != null)
            {
                parentSubOrder.LastActivityAt = shipmentAt;
            }
        }

        var orderIds = GetOrderIds(selectedPrepareLots);
        await _context.SaveChangesAsync();
        await RefreshOrdersReadModelAsync(orderIds);

        return new ServiceResult<CreateShipmentLotsResponseDto>(
            ServiceResultType.Success,
            new CreateShipmentLotsResponseDto
            {
                ShipmentId = shipmentId,
                DeliveryBy = deliveryBy,
                UpdatedLots = selectedPrepareLots.Count,
                LotNos = selectedPrepareLots
                    .Select(x => x.LotNo)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                    .ToList()
            });
    }

    public async Task<ServiceResult<ShipmentDetailResponseDto>> GetShipmentByIdAsync(string shipmentId)
    {
        var normalizedShipmentId = shipmentId?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedShipmentId))
        {
            return new ServiceResult<ShipmentDetailResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "ShipmentId is required.");
        }

        var rows = await (
            from lot in _context.OrderSubItemPrepareLots.AsNoTracking()
            join subItem in _context.OrderSubItems.AsNoTracking()
                on lot.OrderSubItemId equals subItem.Id
            join subOrder in _context.OrderSubOrders.AsNoTracking()
                on subItem.OrderSubOrderId equals subOrder.Id
            join order in _context.Orders.AsNoTracking()
                on subOrder.OrderId equals order.Id
            where lot.ShipmentId == normalizedShipmentId
            orderby lot.LotNo
            select new ShipmentLotDetailDto
            {
                OrderId = order.Id,
                OrderNo = order.OrderNo,
                SubOrderId = subOrder.Id,
                SubOrderNo = subOrder.SubOrderNo,
                LotNo = lot.LotNo,
                Qty = lot.Qty,
                Status = lot.Status,
                ShipmentAt = lot.ShipmentAt,
                ReceivedAt = lot.ReceivedAt,
                DeliveryBy = lot.DeliveryBy,
                TransportMode = subOrder.TransportMode
            })
            .ToListAsync();

        if (rows.Count == 0)
        {
            return new ServiceResult<ShipmentDetailResponseDto>(
                ServiceResultType.NotFound,
                ErrorMessage: $"Shipment not found: {normalizedShipmentId}.");
        }

        var data = new ShipmentDetailResponseDto
        {
            TotalLots = rows.Count,
            TotalQty = rows.Sum(x => x.Qty),
            Lots = rows.Select(x => new ShipmentLotDetailDto
            {
                ShipmentId = normalizedShipmentId,
                OrderId = x.OrderId,
                OrderNo = x.OrderNo,
                SubOrderId = x.SubOrderId,
                SubOrderNo = x.SubOrderNo,
                LotNo = x.LotNo,
                Qty = x.Qty,
                Status = string.IsNullOrWhiteSpace(x.Status) ? null : x.Status,
                ShipmentAt = x.ShipmentAt,
                ReceivedAt = x.ReceivedAt,
                DeliveryBy = string.IsNullOrWhiteSpace(x.DeliveryBy) ? null : x.DeliveryBy,
                TransportMode = string.IsNullOrWhiteSpace(x.TransportMode) ? null : TransportMode.Normalize(x.TransportMode)
            }).ToList()
        };

        return new ServiceResult<ShipmentDetailResponseDto>(
            ServiceResultType.Success,
            data);
    }

    public async Task<ServiceResult> ArriveShipmentLotsAsync(string shipmentId, ArriveShipmentLotsDto dto)
    {
        var normalizedShipmentId = shipmentId?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedShipmentId))
        {
            return new ServiceResult(ServiceResultType.ValidationError, "ShipmentId is required.");
        }

        var lotNos = NormalizeLotNos(dto.Lots.Select(x => x.LotNo));
        if (lotNos.Count == 0)
        {
            return new ServiceResult(ServiceResultType.ValidationError, "Lots is required.");
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();
        await _context.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(7141, hashtext({normalizedShipmentId}));");

        var prepareLots = await _context.OrderSubItemPrepareLots
            .Include(x => x.OrderSubItem!)
                .ThenInclude(x => x.OrderSubOrder!)
                    .ThenInclude(x => x.Order!)
                        .ThenInclude(x => x.OrderStepLogs)
            .Where(x => x.ShipmentId == normalizedShipmentId)
            .Where(x => lotNos.Contains(x.LotNo))
            .ToListAsync();

        var selectedPrepareLotsResult = SelectSinglePrepareLotPerLotNo(prepareLots, lotNos);
        if (!selectedPrepareLotsResult.IsSuccess)
        {
            await transaction.RollbackAsync();
            return new ServiceResult(
                selectedPrepareLotsResult.Type,
                selectedPrepareLotsResult.ErrorMessage);
        }

        var selectedPrepareLots = selectedPrepareLotsResult.Data!;
        var lotsToArrive = selectedPrepareLots
            .Where(lot => !IsTerminalReceivedLot(lot))
            .Where(lot => !string.Equals(lot.Status, PrepareLotStatus.Arrived, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (lotsToArrive.Count == 0)
        {
            await transaction.CommitAsync();
            return new ServiceResult(ServiceResultType.Success);
        }

        var arrivedAt = DateTime.UtcNow;
        var arrivedSubOrders = lotsToArrive
            .Where(lot => lot.OrderSubItem?.OrderSubOrder != null)
            .Select(lot => lot.OrderSubItem!.OrderSubOrder!)
            .GroupBy(subOrder => subOrder.Id)
            .Select(group => group.First())
            .ToList();

        foreach (var lot in lotsToArrive)
        {
            lot.Status = PrepareLotStatus.Arrived;
        }

        foreach (var subOrder in arrivedSubOrders)
        {
            subOrder.LastActivityAt = arrivedAt;
            subOrder.ArriveAt ??= arrivedAt;
        }

        var orderIds = GetOrderIds(lotsToArrive);
        var orders = await _context.Orders
            .Include(x => x.OrderStepLogs)
            .Where(x => orderIds.Contains(x.Id))
            .ToListAsync();
        var ordersById = orders.ToDictionary(x => x.Id);

        foreach (var subOrder in arrivedSubOrders)
        {
            if (!ordersById.TryGetValue(subOrder.OrderId, out var order))
            {
                continue;
            }

            if (order.OrderStepLogs.Any(x => x.SubOrderId == subOrder.Id && x.ArriveAt.HasValue))
            {
                continue;
            }

            order.OrderStepLogs.Add(new OrderStepLog
            {
                OrderId = order.Id,
                SubOrderId = subOrder.Id,
                StepName = PrepareLotStatus.Arrived,
                ActionStatus = "CONFIRMED",
                StepAt = arrivedAt,
                ArriveAt = arrivedAt,
                ActionByName = "SYSTEM"
            });
        }

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        await RefreshOrdersReadModelAsync(orderIds);
        await _orderNotificationService.CreateLotArrivedNotificationsAsync(
            normalizedShipmentId,
            lotsToArrive);

        return new ServiceResult(ServiceResultType.Success);
    }

    public async Task<ServiceResult> CompleteShipmentLotsAsync(string shipmentId, CompleteShipmentLotsDto dto)
    {
        var normalizedShipmentId = shipmentId?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedShipmentId))
        {
            return new ServiceResult(ServiceResultType.ValidationError, "ShipmentId is required.");
        }

        var currentUser = GetCurrentUserFromToken();
        if (!currentUser.IsSuccess)
        {
            return new ServiceResult(
                ServiceResultType.ValidationError,
                currentUser.ErrorMessage);
        }
        var authenticatedUser = currentUser.Data!;
        var receivedBy = authenticatedUser.UserName;
        var cancellationToken = _httpContextAccessor.HttpContext?.RequestAborted ?? CancellationToken.None;

        var lotNos = NormalizeLotNos(dto.Lots.Select(x => x.LotNo));
        if (lotNos.Count == 0)
        {
            return new ServiceResult(ServiceResultType.ValidationError, "Lots is required.");
        }

        var prepareLots = await _context.OrderSubItemPrepareLots
            .Include(x => x.OrderSubItem!)
                .ThenInclude(x => x.OrderSubOrder!)
                    .ThenInclude(x => x.Order!)
            .Where(x => x.ShipmentId == normalizedShipmentId)
            .Where(x => lotNos.Contains(x.LotNo))
            .ToListAsync();

        var prepareLotsByLotNo = prepareLots
            .GroupBy(x => x.LotNo, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        if (!HasAllLots(prepareLots, lotNos, out var missingLotNos))
        {
            return new ServiceResult(
                ServiceResultType.NotFound,
                $"LotNo not found: {string.Join(", ", missingLotNos)}.");
        }

        var duplicatedLotNos = prepareLotsByLotNo
            .Where(x => x.Value.Count > 1)
            .Select(x => x.Key)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (duplicatedLotNos.Count > 0)
        {
            _logger.LogWarning(
                "CompleteShipmentLotsAsync found duplicated lot rows. ShipmentId={ShipmentId} LotNos={LotNos}",
                normalizedShipmentId,
                string.Join(", ", duplicatedLotNos));
        }

        var selectedPrepareLots = lotNos
            .SelectMany(lotNo => prepareLotsByLotNo.TryGetValue(lotNo, out var lots) ? lots : [])
            .ToList();

        var orderIds = GetOrderIds(selectedPrepareLots);
        var ordersById = await _context.Orders
            .AsNoTracking()
            .Where(x => orderIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id);

        var lotOrderValidation = ValidateLotsHaveOrderContext(selectedPrepareLots, ordersById);
        if (!lotOrderValidation.IsSuccess)
        {
            return lotOrderValidation;
        }

        var inventoryLocationValidation = await ValidateInventoryLotLocationTypesAsync(
            selectedPrepareLots,
            ordersById,
            cancellationToken);
        if (!inventoryLocationValidation.IsSuccess)
        {
            return inventoryLocationValidation;
        }

        var permissionValidation = await ValidateReceivePermissionAsync(
            selectedPrepareLots,
            authenticatedUser,
            cancellationToken);
        if (!permissionValidation.IsSuccess)
        {
            return permissionValidation;
        }

        var notArrivedLotNos = lotNos
            .Where(lotNo => prepareLotsByLotNo.TryGetValue(lotNo, out var lots) &&
                            lots.Any(x => !string.Equals(x.Status, PrepareLotStatus.Arrived, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (notArrivedLotNos.Count > 0)
        {
            return new ServiceResult(
                ServiceResultType.ValidationError,
                $"Lots must be ARRIVED before complete: {string.Join(", ", notArrivedLotNos)}.");
        }

        var rejectReasonByLotNo = dto.Lots
            .Where(x => !string.IsNullOrWhiteSpace(x.LotNo))
            .GroupBy(x => x.LotNo.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.Select(x => x.RejectReason).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x))?.Trim(),
                StringComparer.OrdinalIgnoreCase);

        await using var transaction = await _context.Database.BeginTransactionAsync();
        var receivedAt = NormalizeToUtc(dto.ReceivedAt) ?? DateTime.UtcNow;
        foreach (var lot in selectedPrepareLots)
        {
            lot.ReceivedBy = receivedBy;
            lot.ReceivedByAuthUserKey = authenticatedUser.AuthUserKey;
            lot.ReceivedAt = receivedAt;
            lot.RejectReason = rejectReasonByLotNo.TryGetValue(lot.LotNo, out var rejectReason)
                ? rejectReason
                : null;
            lot.Status = string.IsNullOrWhiteSpace(lot.RejectReason)
                ? PrepareLotStatus.Delivered
                : PrepareLotStatus.Reject;
        }

        foreach (var subItemGroup in selectedPrepareLots
                     .Where(x => x.OrderSubItem != null)
                     .GroupBy(x => x.OrderSubItemId))
        {
            var subItem = subItemGroup.First().OrderSubItem!;
            subItem.QtyReceive = subItemGroup
                .Where(x => string.Equals(x.Status, PrepareLotStatus.Delivered, StringComparison.OrdinalIgnoreCase))
                .Sum(x => x.Qty);
            if (subItem.OrderSubOrder != null)
            {
                subItem.OrderSubOrder.LastActivityAt = receivedAt;
            }
        }

        var orderIdsForSync = GetOrderIds(selectedPrepareLots);
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        var syncedOrderIds = await _orderLotStateSyncService.SyncOrdersAsync(
            orderIdsForSync,
            receivedAt,
            receivedBy,
            cancellationToken);
        await RefreshOrdersReadModelAsync(orderIdsForSync.Concat(syncedOrderIds));

        if (dto.NotificationId.HasValue)
        {
            await _orderNotificationService.MarkAsReadAsync(dto.NotificationId.Value);
        }

        await _orderNotificationService.MarkShipmentLotsAsReadAsync(
            normalizedShipmentId,
            lotNos);

        return new ServiceResult(ServiceResultType.Success);
    }

    private static List<string> NormalizeLotNos(IEnumerable<string?> lotNos)
    {
        return lotNos
            .Select(x => x?.Trim() ?? string.Empty)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static bool HasAllLots(
        IReadOnlyCollection<OrderSubItemPrepareLot> prepareLots,
        IReadOnlyCollection<string> lotNos,
        out List<string> missingLotNos)
    {
        var found = prepareLots
            .Select(x => x.LotNo)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        missingLotNos = lotNos
            .Where(x => !found.Contains(x))
            .ToList();
        return missingLotNos.Count == 0;
    }

    private static ServiceResult<List<OrderSubItemPrepareLot>> SelectSinglePrepareLotPerLotNo(
        IReadOnlyCollection<OrderSubItemPrepareLot> prepareLots,
        IReadOnlyCollection<string> lotNos)
    {
        if (!HasAllLots(prepareLots, lotNos, out var missingLotNos))
        {
            return new ServiceResult<List<OrderSubItemPrepareLot>>(
                ServiceResultType.NotFound,
                ErrorMessage: $"LotNo not found: {string.Join(", ", missingLotNos)}.");
        }

        var selectedLots = new List<OrderSubItemPrepareLot>();
        foreach (var lotNo in lotNos)
        {
            var candidates = prepareLots
                .Where(x => string.Equals(x.LotNo, lotNo, StringComparison.OrdinalIgnoreCase))
                .OrderBy(x => HasShipmentAssignment(x))
                .ThenByDescending(x => string.Equals(x.Status, PrepareLotStatus.Pending, StringComparison.OrdinalIgnoreCase))
                .ThenBy(x => x.CreatedAt)
                .ThenBy(x => x.Id)
                .ToList();

            selectedLots.Add(candidates[0]);
        }

        return new ServiceResult<List<OrderSubItemPrepareLot>>(
            ServiceResultType.Success,
            selectedLots);
    }

    private static bool HasShipmentAssignment(OrderSubItemPrepareLot lot)
    {
        return !string.IsNullOrWhiteSpace(lot.ShipmentId);
    }

    private static bool IsTerminalReceivedLot(OrderSubItemPrepareLot lot)
    {
        return string.Equals(lot.Status, PrepareLotStatus.Delivered, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(lot.Status, PrepareLotStatus.Reject, StringComparison.OrdinalIgnoreCase) ||
               lot.ReceivedAt.HasValue ||
               !string.IsNullOrWhiteSpace(lot.RejectReason);
    }

    private static bool CanCreateShipmentForLot(OrderSubItemPrepareLot lot)
    {
        if (HasShipmentAssignment(lot))
        {
            return false;
        }

        var status = PrepareLotStatus.Normalize(lot.Status);
        return string.Equals(status, PrepareLotStatus.Pending, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(status, "ORDER_PLACED", StringComparison.OrdinalIgnoreCase);
    }

    private static List<int> GetOrderIds(IEnumerable<OrderSubItemPrepareLot> prepareLots)
    {
        return prepareLots
            .Where(x => x.OrderSubItem != null &&
                        x.OrderSubItem.OrderSubOrder != null)
            .Select(x => x.OrderSubItem!.OrderSubOrder!.OrderId)
            .Distinct()
            .ToList();
    }

    private async Task RefreshOrdersReadModelAsync(IEnumerable<int> orderIds)
    {
        var normalizedOrderIds = orderIds
            .Where(x => x > 0)
            .Distinct()
            .ToList();

        if (normalizedOrderIds.Count == 0)
        {
            return;
        }

        try
        {
            await _orderReadModelDirtyQueueService.EnqueueOrdersAsync(normalizedOrderIds);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to enqueue order(s) {OrderIds} for read-model refresh after shipment update.",
                string.Join(", ", normalizedOrderIds));
        }

        foreach (var orderId in normalizedOrderIds)
        {
            try
            {
                await _orderReadModelRefreshService.RefreshOrderReadModelAsync(orderId);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to refresh order {OrderId} read model after shipment update.", orderId);
            }
        }
    }

    private ServiceResult<AuthenticatedShipmentUser> GetCurrentUserFromToken()
    {
        var user = _httpContextAccessor.HttpContext?.User;
        if (user?.Identity?.IsAuthenticated != true)
        {
            return new ServiceResult<AuthenticatedShipmentUser>(
                ServiceResultType.ValidationError,
                ErrorMessage: "Authenticated user not found in token.");
        }

        var authUserKey = GetFirstClaimValue(user,
            ClaimTypes.NameIdentifier,
            "sub",
            "preferred_username",
            "unique_name",
            ClaimTypes.Name,
            "name");

        if (string.IsNullOrWhiteSpace(authUserKey))
        {
            return new ServiceResult<AuthenticatedShipmentUser>(
                ServiceResultType.ValidationError,
                ErrorMessage: "User identity claim was not found in token.");
        }

        var userName = GetFirstClaimValue(user,
            ClaimTypes.Name,
            "name",
            "preferred_username",
            "username",
            "unique_name");

        if (string.IsNullOrWhiteSpace(userName))
        {
            return new ServiceResult<AuthenticatedShipmentUser>(
                ServiceResultType.ValidationError,
                ErrorMessage: "User name claim was not found in token.");
        }

        return new ServiceResult<AuthenticatedShipmentUser>(
            ServiceResultType.Success,
            new AuthenticatedShipmentUser(authUserKey.Trim(), userName.Trim()));
    }

    private static string? GetFirstClaimValue(ClaimsPrincipal user, params string[] claimTypes)
    {
        foreach (var claimType in claimTypes)
        {
            var value = user.FindFirst(claimType)?.Value;
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return null;
    }

    private static DateTime? NormalizeToUtc(DateTime? value)
    {
        if (!value.HasValue)
        {
            return null;
        }

        return value.Value.Kind switch
        {
            DateTimeKind.Utc => value.Value,
            DateTimeKind.Local => value.Value.ToUniversalTime(),
            DateTimeKind.Unspecified => DateTime.SpecifyKind(value.Value, DateTimeKind.Utc),
            _ => value.Value
        };
    }

    private static ServiceResult ValidateLotsHaveOrderContext(
        IEnumerable<OrderSubItemPrepareLot> prepareLots,
        IReadOnlyDictionary<int, Order> ordersById)
    {
        var lotsWithoutOrderContext = prepareLots
            .Where(x => x.OrderSubItem == null ||
                        x.OrderSubItem.OrderSubOrder == null ||
                        !ordersById.ContainsKey(x.OrderSubItem.OrderSubOrder.OrderId))
            .Select(x => x.LotNo)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return lotsWithoutOrderContext.Count == 0
            ? new ServiceResult(ServiceResultType.Success)
            : new ServiceResult(
                ServiceResultType.ValidationError,
                $"Lots are not linked to an order: {string.Join(", ", lotsWithoutOrderContext)}.");
    }

    private async Task<ServiceResult> ValidateInventoryLotLocationTypesAsync(
        IReadOnlyCollection<OrderSubItemPrepareLot> prepareLots,
        IReadOnlyDictionary<int, Order> ordersById,
        CancellationToken cancellationToken)
    {
        var lotGroups = prepareLots
            .Select(lot =>
            {
                var subOrder = lot.OrderSubItem?.OrderSubOrder;
                var orderId = subOrder?.OrderId ?? 0;
                var order = orderId > 0 && ordersById.TryGetValue(orderId, out var matchedOrder)
                    ? matchedOrder
                    : null;

                return new
                {
                    Lot = lot,
                    SubOrder = subOrder,
                    Order = order
                };
            })
            .Where(x => x.Order != null && x.SubOrder != null)
            .GroupBy(x => new InventoryLotLocationValidationKey(
                x.Lot.PartNo.Trim(),
                x.Order!.WONo.Trim(),
                GetExpectedInventoryLocationType(x.SubOrder!.LocationType)));

        foreach (var group in lotGroups)
        {
            if (string.IsNullOrWhiteSpace(group.Key.PartNo) ||
                string.IsNullOrWhiteSpace(group.Key.WorkOrder) ||
                string.IsNullOrWhiteSpace(group.Key.ExpectedLocationType))
            {
                return new ServiceResult(
                    ServiceResultType.ValidationError,
                    "Cannot validate lot location type because order or lot information is incomplete.");
            }

            var lotNos = group
                .Select(x => x.Lot.LotNo?.Trim())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var whResult = await _warehouseApiClient.SearchInventoryLotsAsync(
                new WarehouseInventoryLotsApiRequest
                {
                    PartNo = group.Key.PartNo,
                    WorkOrder = group.Key.WorkOrder,
                    LocationType = group.Key.ExpectedLocationType,
                    AvailableOnly = false
                },
                cancellationToken);

            if (!whResult.IsSuccess || whResult.Data == null)
            {
                return new ServiceResult(
                    ServiceResultType.ValidationError,
                    whResult.ErrorMessage ?? "Cannot validate lot location type from Warehouse API.");
            }

            var inventoryLotsByLotNo = (whResult.Data.Data ?? [])
                .Where(x => !string.IsNullOrWhiteSpace(x.LotNo))
                .GroupBy(x => x.LotNo!.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

            foreach (var lotNo in lotNos)
            {
                if (!inventoryLotsByLotNo.TryGetValue(lotNo, out var inventoryLot))
                {
                    return new ServiceResult(
                        ServiceResultType.ValidationError,
                        $"LotNo {lotNo} was not found in Warehouse inventory for validation.");
                }

                var actualLocationType = LocationTypeMapper.ToOmsLocationType(inventoryLot.LocationType);
                var expectedLocationType = group.Key.ExpectedOmsLocationType;
                if (!string.Equals(actualLocationType, expectedLocationType, StringComparison.OrdinalIgnoreCase))
                {
                    var expectedDisplayLocationType = string.Equals(
                            group.Key.ExpectedLocationType,
                            WarehouseLocationTypes.Production,
                            StringComparison.OrdinalIgnoreCase)
                        ? WarehouseLocationTypes.Production
                        : WarehouseLocationTypes.Wip;

                    return new ServiceResult(
                        ServiceResultType.ValidationError,
                        $"LotNo {lotNo} must be located in {expectedDisplayLocationType} before it can be completed.");
                }
            }
        }

        return new ServiceResult(ServiceResultType.Success);
    }

    private async Task<ServiceResult> ValidateReceivePermissionAsync(
        IReadOnlyCollection<OrderSubItemPrepareLot> prepareLots,
        AuthenticatedShipmentUser user,
        CancellationToken cancellationToken)
    {
        if (prepareLots.Count == 0)
        {
            return new ServiceResult(ServiceResultType.ValidationError, "Lots are required.");
        }

        var profile = await _context.AppUsers
            .AsNoTracking()
            .Include(x => x.Department)
            .FirstOrDefaultAsync(x => x.AuthUserKey == user.AuthUserKey && x.IsActive);

        if (profile == null)
        {
            return new ServiceResult(ServiceResultType.ValidationError, "User not found.");
        }

        if (AccessRoles.IsAdmin(profile.RoleName))
        {
            return new ServiceResult(ServiceResultType.Success);
        }

        var isProductionSupervisor = OrderPermissionRules.IsProductionSupervisor(profile);
        var accessibleLines = isProductionSupervisor
            ? await _userLineScopeService.GetAccessibleLinesAsync(cancellationToken)
            : Array.Empty<string>();

        var unauthorizedLots = new List<OrderSubItemPrepareLot>();
        foreach (var lot in prepareLots)
        {
            if (OrderPermissionRules.CanReceiveShipmentLot(profile, lot, user.AuthUserKey, accessibleLines))
            {
                continue;
            }

            unauthorizedLots.Add(lot);
        }

        if (unauthorizedLots.Count == 0)
        {
            return new ServiceResult(ServiceResultType.Success);
        }

        var lotNosWithoutPermission = unauthorizedLots
            .Select(x => x.LotNo)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new ServiceResult(
            ServiceResultType.ValidationError,
            lotNosWithoutPermission.Count > 0
                ? $"You do not have permission to receive shipment lot(s): {string.Join(", ", lotNosWithoutPermission)}."
                : "You do not have permission to receive shipment lots.");
    }

    private static string NormalizeLocationTypeKey(string? value)
    {
        return LocationTypeMapper.ToPermissionKey(value);
    }

    private static string GetExpectedInventoryLocationType(string? orderLocationType)
    {
        return OrderPermissionRules.IsWipLocationType(orderLocationType)
            ? WarehouseLocationTypes.Production
            : WarehouseLocationTypes.Wip;
    }

    private sealed record AuthenticatedShipmentUser(string AuthUserKey, string UserName);
    private sealed record InventoryLotLocationValidationKey(
        string PartNo,
        string WorkOrder,
        string ExpectedLocationType)
    {
        public string ExpectedOmsLocationType => string.Equals(
                ExpectedLocationType,
                WarehouseLocationTypes.Production,
                StringComparison.OrdinalIgnoreCase)
            ? LocationTypeMapper.Production
            : LocationTypeMapper.WorkInProcess;
    }

    private static class WarehouseLocationTypes
    {
        public const string Production = "Production";
        public const string Wip = "WIP";
    }
}
