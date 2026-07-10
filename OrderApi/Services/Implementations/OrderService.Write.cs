using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using OrderApi.Authorization;
using OrderApi.Domain;
using OrderApi.Dtos;
using OrderApi.Models;
using OrderApi.Realtime;
using OrderApi.Services.Common;
using OrderApi.Services.External.Warehouse;

namespace OrderApi.Services.Implementations;

public partial class OrderService
{
    public async Task<ServiceResult<CreateOrderResponseDto>> CreateOrderAsync(CreateOrderDto dto)
    {
        var currentUser = GetCurrentUserFromToken();
        if (!currentUser.IsSuccess)
        {
            return new ServiceResult<CreateOrderResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: currentUser.ErrorMessage);
        }

        var workOrderNo = dto.WoNo.Trim();
        var model = dto.Model.Trim();
        var line = dto.Line.Trim();
        var resolvedOrderType = ResolveOrderType(dto.OrderType);
        var resolvedStation = ResolveOrderStation(dto);
        var currentProfile = await GetCurrentUserProfileAsync();

        if (OrderPermissionRules.RequiresWipSupervisorPlanOnly(currentProfile, resolvedOrderType))
        {
            return new ServiceResult<CreateOrderResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "WIP Supervisor can create PLAN orders only.");
        }

        if (dto.Items == null || dto.Items.Count == 0)
            return new ServiceResult<CreateOrderResponseDto>(ServiceResultType.ValidationError, ErrorMessage: "At least one item is required.");

        var missingMaterialNoItem = dto.Items.FirstOrDefault(x => string.IsNullOrWhiteSpace(x.MaterialNo));
        if (missingMaterialNoItem != null)
        {
            return new ServiceResult<CreateOrderResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "MaterialNo is required for every item.");
        }

        var requestedDropoffStations = GetRequestedDropoffStations(dto);
        var normalizedDropoffStation = NormalizeDropoffStationKey(dto.DropoffStation);
        if (!requestedDropoffStations.Contains(normalizedDropoffStation))
        {
            requestedDropoffStations.Add(normalizedDropoffStation);
            requestedDropoffStations = requestedDropoffStations
                .Distinct(StringComparer.Ordinal)
                .OrderBy(x => x, StringComparer.Ordinal)
                .ToList();
        }

        foreach (var dropoffStation in requestedDropoffStations)
        {
            var createPolicy = await _accessPolicyService.GetCreateOrderPolicyResultAsync(dropoffStation, dto.TimeToUse);
            if (!createPolicy.IsAllowed)
            {
                return new ServiceResult<CreateOrderResponseDto>(
                    ServiceResultType.ValidationError,
                    ErrorMessage: createPolicy.ErrorMessage ?? $"You do not have permission to create order for dropoff station '{dropoffStation}'.");
            }
        }

        var authenticatedUser = currentUser.Data!;
        var requesterKey = GetRequesterKey(authenticatedUser);
        var idempotencyKey = GetCreateOrderIdempotencyKey();
        var requestHash = ComputeCreateOrderRequestHash(dto);
        OrderCreateIdempotency? createOrderIdempotency = null;

        var accessibleLocationTypes = await _accessPolicyService.GetOrderCreationLocationTypesAsync();
        var accessibleLocationTypeSet = accessibleLocationTypes
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(NormalizeLocationPermissionKey)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (accessibleLocationTypeSet.Count == 0)
        {
            return new ServiceResult<CreateOrderResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "No location type is available for current user.");
        }

        var creationPlanResult = OrderCreationPlanner.Build(dto.Items);
        if (!creationPlanResult.IsSuccess || creationPlanResult.Data == null)
        {
            return new ServiceResult<CreateOrderResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: creationPlanResult.ErrorMessage);
        }

        var creationPlan = creationPlanResult.Data;
        var materialRequestItems = new List<WarehouseMaterialRequestApiItem>();
        var expectedMaterialRequestQtys = new List<decimal>();
        foreach (var plannedItem in creationPlan.Items)
        {
            var item = plannedItem.SourceItem;
            var materialNo = item.MaterialNo.Trim();
            var requestedRows = plannedItem.RequestedRows;
            var permissionLocationTypes = requestedRows
                .Select(x => x.LocationType)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var deniedLocationType = permissionLocationTypes
                .FirstOrDefault(locationType => !accessibleLocationTypeSet.Contains(NormalizeLocationPermissionKey(locationType)));
            if (!string.IsNullOrWhiteSpace(deniedLocationType))
            {
                return new ServiceResult<CreateOrderResponseDto>(
                    ServiceResultType.ValidationError,
                    ErrorMessage: $"You do not have permission to create order item from location type '{deniedLocationType}'.");
            }

            if (item.QtyRequest <= 0)
            {
                return new ServiceResult<CreateOrderResponseDto>(
                    ServiceResultType.ValidationError,
                    ErrorMessage: $"Material {materialNo} QtyRequest must be greater than 0.");
            }

            materialRequestItems.Add(new WarehouseMaterialRequestApiItem
            {
                WorkOrderNo = workOrderNo,
                PartNo = materialNo,
                Quantity = item.QtyRequest,
                ReserveLocationId = item.IdDropoffStation ?? dto.IdDropoffStation,
                ReserveLocation = item.DropoffStation.Trim()
            });
            expectedMaterialRequestQtys.Add(item.QtyRequest);
        }

        var stockAvailabilityError = await ValidateOrderCreateStockAvailabilityAsync(
            creationPlan.StockRows,
            workOrderNo);
        if (stockAvailabilityError != null)
        {
            return new ServiceResult<CreateOrderResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: stockAvailabilityError);
        }

        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            var idempotencyStartResult = await TryStartCreateOrderIdempotencyAsync(
                requesterKey,
                idempotencyKey,
                requestHash);

            if (idempotencyStartResult.Result != null)
            {
                createOrderIdempotency = await TryResumeStaleCreateOrderIdempotencyAsync(
                        requesterKey,
                        idempotencyKey,
                        requestHash);

                if (createOrderIdempotency == null)
                {
                    return idempotencyStartResult.Result;
                }
            }
            else
            {
                createOrderIdempotency = idempotencyStartResult.Record;
            }
        }

        IDbContextTransaction? transaction = null;
        Order? order = null;
        List<OrderItem> createdOrderItems = new();
        string? materialRequestMessage = null;
        try
        {
            var nextOrderNo = await GetNextOrderNoAsync();
            transaction = await _context.Database.BeginTransactionAsync();
            await AcquireCreateOrderBusinessLockAsync(dto, resolvedOrderType, resolvedStation);
            var normalizedTimeToUse = NormalizeToUtc(dto.TimeToUse);
            order = new Order
            {
                OrderNo = nextOrderNo,
                Line = line,
                WONo = workOrderNo,
                Model = model,
                OrderType = resolvedOrderType,
                IdDropoffStation = dto.IdDropoffStation,
                DropoffStation = NormalizeDropoffStationKey(dto.DropoffStation),
                DropoffStationCode = NormalizeDropoffStationCode(dto.DropoffStationCode, dto.DropoffStation),
                Station = resolvedStation,
                TimeToUse = normalizedTimeToUse,
                CreatedById = authenticatedUser.UserId,
                CreatedByAuthUserKey = authenticatedUser.AuthUserKey,
                CreatedByName = authenticatedUser.UserName,
                CurrentStatus = OrderStatusMapper.ToDb(OrderStatus.PENDING),
                WarehouseMaterialRequestSyncStatus = materialRequestItems.Count > 0
                    ? WarehouseMaterialRequestSyncProcessing
                    : WarehouseMaterialRequestSyncSucceeded,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            _context.Orders.Add(order);
            await _context.SaveChangesAsync();

            _context.OrderStepLogs.Add(await CreateOrderStepLogAsync(
                order.Id,
                OrderStatusMapper.ToDb(OrderStatus.PENDING),
                "CREATED",
                order.CreatedAt,
                authenticatedUser));

            foreach (var plannedItem in creationPlan.Items)
            {
                var item = plannedItem.SourceItem;
                var orderItem = new OrderItem
                {
                    OrderId = order.Id,
                    WorkOrderMaterialSnapshotId = 0,
                    MaterialNo = item.MaterialNo.Trim(),
                    MaterialDes = item.MaterialDes.Trim(),
                    Unit = item.Unit.Trim(),
                    LoadType = string.IsNullOrWhiteSpace(item.LoadType) ? null : item.LoadType.Trim(),
                    LocationType = ResolveOrderItemLocationType(item),
                    IdDropoffStation = item.IdDropoffStation ?? dto.IdDropoffStation,
                    DropoffStation = NormalizeDropoffStationKey(item.DropoffStation),
                    DropoffStationCode = NormalizeDropoffStationCode(item.DropoffStationCode, item.DropoffStation, dto.DropoffStationCode, dto.DropoffStation),
                    Station = ResolveOrderItemStation(item, resolvedStation),
                    MaterialRequestId = null,
                    QtyRequest = item.QtyRequest
                };

                _context.OrderItems.Add(orderItem);
                createdOrderItems.Add(orderItem);
                plannedItem.OrderItem = orderItem;
            }

            await _context.SaveChangesAsync();
            await CreateOrderSubOrdersAsync(order, creationPlan.Items);
            await transaction.CommitAsync();
            await transaction.DisposeAsync();
            transaction = null;

            if (materialRequestItems.Count > 0)
            {
                var materialRequestOutcome = await CreateMaterialRequestWithClientRetryAsync(
                    new WarehouseMaterialRequestsApiRequest
                    {
                        Items = materialRequestItems
                    },
                    createdOrderItems.Count,
                    expectedMaterialRequestQtys);

                order.WarehouseMaterialRequestSyncAttemptCount = materialRequestOutcome.AttemptCount;
                order.WarehouseMaterialRequestSyncLastAttemptAt = DateTime.UtcNow;

                if (materialRequestOutcome.Success && materialRequestOutcome.Response != null)
                {
                    materialRequestMessage = materialRequestOutcome.Response.Message;
                    var materialRequestRows = materialRequestOutcome.Response.Requests ?? [];

                    await using var finalizeTransaction = await _context.Database.BeginTransactionAsync();

                    for (var index = 0; index < createdOrderItems.Count; index++)
                    {
                        createdOrderItems[index].MaterialRequestId = materialRequestRows[index].Id;
                    }

                    order.WarehouseMaterialRequestSyncStatus = WarehouseMaterialRequestSyncSucceeded;
                    order.WarehouseMaterialRequestSyncLastError = null;

                    if (createOrderIdempotency != null)
                    {
                        createOrderIdempotency.Status = OrderCreateIdempotencyCompleted;
                        createOrderIdempotency.OrderId = order.Id;
                        createOrderIdempotency.ErrorMessage = null;
                        createOrderIdempotency.UpdatedAt = DateTime.UtcNow;
                    }

                    await _context.SaveChangesAsync();
                    await finalizeTransaction.CommitAsync();
                }
                else
                {
                    order.WarehouseMaterialRequestSyncStatus = WarehouseMaterialRequestSyncFailed;
                    order.WarehouseMaterialRequestSyncLastError = materialRequestOutcome.ErrorMessage
                        ?? "Cannot create material request in Warehouse API.";
                    materialRequestMessage = materialRequestOutcome.ErrorMessage;

                    if (createOrderIdempotency != null)
                    {
                        createOrderIdempotency.Status = OrderCreateIdempotencyCompleted;
                        createOrderIdempotency.OrderId = order.Id;
                        createOrderIdempotency.ErrorMessage = null;
                        createOrderIdempotency.UpdatedAt = DateTime.UtcNow;
                    }

                    await _context.SaveChangesAsync();
                }
            }
            else
            {
                order.WarehouseMaterialRequestSyncStatus = WarehouseMaterialRequestSyncSucceeded;
                order.WarehouseMaterialRequestSyncAttemptCount = 0;
                order.WarehouseMaterialRequestSyncLastError = null;
                order.WarehouseMaterialRequestSyncLastAttemptAt = null;

                if (createOrderIdempotency != null)
                {
                    createOrderIdempotency.Status = OrderCreateIdempotencyCompleted;
                    createOrderIdempotency.OrderId = order.Id;
                    createOrderIdempotency.ErrorMessage = null;
                    createOrderIdempotency.UpdatedAt = DateTime.UtcNow;
                }

                await _context.SaveChangesAsync();
            }

            var response = BuildCreateOrderResponse(
                order,
                createdOrderItems,
                materialRequestMessage);

            await RefreshOrderReadModelAfterCommitAsync(order.Id);
            await EnqueueOrderReadModelRefreshAsync(order.Id);
            var createdAt = DateTime.UtcNow;
            await PublishOrderCreatedAsync(
                order,
                createdAt,
                createdByAuthUserKey: authenticatedUser.AuthUserKey);
            await PublishOrderStatusChangedAsync(
                order,
                changedAt: createdAt,
                changedByAuthUserKey: authenticatedUser.AuthUserKey);

            return new ServiceResult<CreateOrderResponseDto>(ServiceResultType.Success, response);
        }
        catch (Exception ex)
        {
            if (transaction != null)
            {
                await transaction.RollbackAsync();
            }
            else if (order != null)
            {
                _logger.LogWarning(ex, "Create order aborted after order {OrderId} was already persisted; keeping it for retry.", order.Id);
                order.WarehouseMaterialRequestSyncStatus = WarehouseMaterialRequestSyncFailed;
                order.WarehouseMaterialRequestSyncLastError = ex.InnerException?.Message ?? ex.Message;
                order.WarehouseMaterialRequestSyncLastAttemptAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();
            }

            var message = ex.InnerException?.Message ?? ex.Message;
            if (transaction != null)
            {
                await MarkCreateOrderIdempotencyFailedAsync(createOrderIdempotency, $"Create order failed: {message}");
            }
            return new ServiceResult<CreateOrderResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: $"Create order failed: {message}");
        }
        finally
        {
            if (transaction != null)
            {
                await transaction.DisposeAsync();
            }
        }
    }

    private Task PublishOrderCreatedAsync(
        Order order,
        DateTime createdAt,
        string? createdByAuthUserKey)
    {
        return _realtimePublisher.PublishOrderCreatedAsync(
            new OrderCreatedRealtimeDto
            {
                EventType = RealtimeEventNames.OrderCreated,
                OrderId = order.Id,
                OrderNo = order.OrderNo,
                Line = order.Line,
                DropoffStation = order.DropoffStation,
                OrderType = OrderType.Normalize(order.OrderType),
                CreatedByAuthUserKey = createdByAuthUserKey,
                CreatedAt = createdAt
            });
    }

    public async Task<ServiceResult<CreateOrderResponseDto>> RetryWarehouseMaterialRequestAsync(int id)
    {
        var orderSnapshot = await _context.Orders
            .AsNoTracking()
            .Include(o => o.OrderItems)
            .FirstOrDefaultAsync(o => o.Id == id);

        if (orderSnapshot == null)
        {
            return new ServiceResult<CreateOrderResponseDto>(ServiceResultType.NotFound, ErrorMessage: "Order not found.");
        }

        if (!await _accessPolicyService.CanConfirmOrderAsync())
        {
            return new ServiceResult<CreateOrderResponseDto>(ServiceResultType.ValidationError, ErrorMessage: "You do not have permission to retry warehouse material request.");
        }

        if (!string.Equals(orderSnapshot.CurrentStatus, OrderStatusMapper.ToDb(OrderStatus.PENDING), StringComparison.OrdinalIgnoreCase))
        {
            return new ServiceResult<CreateOrderResponseDto>(ServiceResultType.ValidationError, ErrorMessage: "Only PENDING orders can retry warehouse material request.");
        }

        if (IsWarehouseMaterialRequestSynced(orderSnapshot))
        {
            return new ServiceResult<CreateOrderResponseDto>(ServiceResultType.ValidationError, ErrorMessage: "Warehouse material request is already synced.");
        }

        if (orderSnapshot.OrderItems.Count == 0)
        {
            return new ServiceResult<CreateOrderResponseDto>(ServiceResultType.ValidationError, ErrorMessage: "Order has no items.");
        }

        var now = DateTime.UtcNow;
        if (!IsWarehouseMaterialRequestRetryable(orderSnapshot, now))
        {
            return new ServiceResult<CreateOrderResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "Warehouse material request is already being processed. Please wait before retrying.");
        }

        var claimCutoff = now.AddMinutes(-OrderCreateIdempotencyStaleMinutes);
        var pendingOrderStatus = OrderStatusMapper.ToDb(OrderStatus.PENDING);
        var claimedRows = await _context.Orders
            .Where(o => o.Id == id)
            .Where(o => o.CurrentStatus == pendingOrderStatus)
            .Where(o =>
                o.WarehouseMaterialRequestSyncStatus == WarehouseMaterialRequestSyncFailed ||
                ((o.WarehouseMaterialRequestSyncStatus == WarehouseMaterialRequestSyncPending ||
                  o.WarehouseMaterialRequestSyncStatus == WarehouseMaterialRequestSyncProcessing) &&
                 ((o.WarehouseMaterialRequestSyncLastAttemptAt == null && o.CreatedAt <= claimCutoff) ||
                  (o.WarehouseMaterialRequestSyncLastAttemptAt != null && o.WarehouseMaterialRequestSyncLastAttemptAt <= claimCutoff))))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(o => o.WarehouseMaterialRequestSyncStatus, WarehouseMaterialRequestSyncProcessing)
                .SetProperty(o => o.WarehouseMaterialRequestSyncLastAttemptAt, now)
                .SetProperty(o => o.WarehouseMaterialRequestSyncLastError, (string?)null)
                .SetProperty(o => o.UpdatedAt, now));

        if (claimedRows == 0)
        {
            return new ServiceResult<CreateOrderResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "Warehouse material request retry is already running or is not retryable yet.");
        }

        var order = await _context.Orders
            .AsSplitQuery()
            .Include(o => o.OrderItems)
                .ThenInclude(i => i.SubItems)
                    .ThenInclude(i => i.PrepareLots)
            .Include(o => o.SubOrders)
                .ThenInclude(s => s.SubItems)
                    .ThenInclude(i => i.PrepareLots)
            .FirstAsync(o => o.Id == id);

        var materialRequestItems = new List<WarehouseMaterialRequestApiItem>();
        foreach (var item in order.OrderItems)
        {
            materialRequestItems.Add(new WarehouseMaterialRequestApiItem
            {
                WorkOrderNo = order.WONo,
                PartNo = item.MaterialNo.Trim(),
                Quantity = item.QtyRequest,
                ReserveLocationId = item.IdDropoffStation ?? order.IdDropoffStation ?? 0,
                ReserveLocation = item.DropoffStation.Trim()
            });
        }

        var expectedMaterialRequestQtys = order.OrderItems.Select(x => x.QtyRequest).ToList();
        var materialRequestOutcome = await CreateMaterialRequestWithClientRetryAsync(
            new WarehouseMaterialRequestsApiRequest
            {
                Items = materialRequestItems
            },
            order.OrderItems.Count,
            expectedMaterialRequestQtys);

        order.WarehouseMaterialRequestSyncAttemptCount = materialRequestOutcome.AttemptCount;
        order.WarehouseMaterialRequestSyncLastAttemptAt = DateTime.UtcNow;
        order.UpdatedAt = DateTime.UtcNow;

        if (materialRequestOutcome.Success && materialRequestOutcome.Response != null)
        {
            var materialRequestRows = materialRequestOutcome.Response.Requests ?? [];
            for (var index = 0; index < order.OrderItems.Count; index++)
            {
                order.OrderItems[index].MaterialRequestId = materialRequestRows[index].Id;
            }

            order.WarehouseMaterialRequestSyncStatus = WarehouseMaterialRequestSyncSucceeded;
            order.WarehouseMaterialRequestSyncLastError = null;
            await _context.SaveChangesAsync();

            var response = BuildCreateOrderResponse(
                order,
                order.OrderItems,
                materialRequestOutcome.Response.Message);

            await EnqueueOrderReadModelRefreshAsync(order.Id);
            return new ServiceResult<CreateOrderResponseDto>(ServiceResultType.Success, response);
        }

        order.WarehouseMaterialRequestSyncStatus = WarehouseMaterialRequestSyncFailed;
        order.WarehouseMaterialRequestSyncLastError = materialRequestOutcome.ErrorMessage;
        await _context.SaveChangesAsync();

        var failedResponse = BuildCreateOrderResponse(
            order,
            order.OrderItems,
            materialRequestOutcome.ErrorMessage);
        await EnqueueOrderReadModelRefreshAsync(order.Id);
        return new ServiceResult<CreateOrderResponseDto>(ServiceResultType.Success, failedResponse);
    }

    public async Task<ServiceResult> UpdateOrderAsync(int id, CreateOrderDto dto)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();

        var order = await _context.Orders
            .AsSplitQuery()
            .Include(o => o.OrderItems)
            .Include(o => o.SubOrders)
                .ThenInclude(s => s.SubItems)
            .FirstOrDefaultAsync(o => o.Id == id);

        if (order == null)
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.NotFound, "Order not found.");
        }

        if (!await _accessPolicyService.CanConfirmOrderAsync())
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.ValidationError, "You do not have permission to confirm order.");
        }

        if (order.CurrentStatus != OrderStatusMapper.ToDb(OrderStatus.PENDING))
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.ValidationError, "Only PENDING can be updated.");
        }

        var workOrderNo = dto.WoNo.Trim();
        var model = dto.Model.Trim();
        var line = dto.Line.Trim();
        var resolvedOrderType = ResolveOrderType(dto.OrderType);
        var resolvedStation = ResolveOrderStation(dto);
        var currentProfile = await GetCurrentUserProfileAsync();

        if (OrderPermissionRules.RequiresWipSupervisorPlanOnly(currentProfile, resolvedOrderType))
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.ValidationError, "WIP Supervisor can create PLAN orders only.");
        }

        if (dto.Items == null || dto.Items.Count == 0)
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.ValidationError, "At least one item is required.");
        }

        var missingMaterialNoItem = dto.Items.FirstOrDefault(x => string.IsNullOrWhiteSpace(x.MaterialNo));
        if (missingMaterialNoItem != null)
        {
            await transaction.RollbackAsync();
            return new ServiceResult(
                ServiceResultType.ValidationError,
                "MaterialNo is required for every item.");
        }

        var creationPlanResult = OrderCreationPlanner.Build(dto.Items);
        if (!creationPlanResult.IsSuccess || creationPlanResult.Data == null)
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.ValidationError, creationPlanResult.ErrorMessage);
        }

        var creationPlan = creationPlanResult.Data;

        var requestedDropoffStations = GetRequestedDropoffStations(dto);
        var normalizedDropoffStation = NormalizeDropoffStationKey(dto.DropoffStation);
        if (!requestedDropoffStations.Contains(normalizedDropoffStation))
        {
            requestedDropoffStations.Add(normalizedDropoffStation);
            requestedDropoffStations = requestedDropoffStations
                .Distinct(StringComparer.Ordinal)
                .OrderBy(x => x, StringComparer.Ordinal)
                .ToList();
        }

        foreach (var dropoffStation in requestedDropoffStations)
        {
            var createPolicy = await _accessPolicyService.GetCreateOrderPolicyResultAsync(dropoffStation, dto.TimeToUse);
            if (!createPolicy.IsAllowed)
            {
                await transaction.RollbackAsync();
                return new ServiceResult(
                    ServiceResultType.ValidationError,
                    createPolicy.ErrorMessage ?? $"You do not have permission to create order for dropoff station '{dropoffStation}'.");
            }
        }

        var creationPlanItems = creationPlan.Items;
        if (creationPlanItems.Count == 0)
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.ValidationError, "At least one item is required.");
        }

        order.WONo = workOrderNo;
        order.Model = model;
        order.Line = line;
        order.OrderType = resolvedOrderType;
        order.Station = resolvedStation;
        order.DropoffStation = dto.DropoffStation.Trim();
        order.DropoffStationCode = NormalizeDropoffStationCode(dto.DropoffStationCode, dto.DropoffStation);
        order.TimeToUse = dto.TimeToUse;
        order.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return new ServiceResult(ServiceResultType.Success);
    }
}
