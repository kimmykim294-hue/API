using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OrderApi.Data;
using OrderApi.Domain;
using OrderApi.Dtos;
using OrderApi.Models;
using OrderApi.Services.Common;
using OrderApi.Services.External.Tms;
using OrderApi.Services.External.Warehouse;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public partial class OrderIntegrationRequestProcessorService : IOrderIntegrationRequestProcessorService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private const int ProcessingStaleMinutes = 10;
    private const int MaxAttempts = 5;
    private const string TmsDispatchSyncPending = "Pending";
    private const string TmsDispatchSyncSucceeded = "Succeeded";
    private const string TmsDispatchSyncFailed = "Failed";
    private readonly AppDbContext _context;
    private readonly ITmsDispatchClient _tmsDispatchClient;
    private readonly IWarehouseAssignmentService _warehouseAssignmentService;
    private readonly ITmsDispatchWorkflow _tmsDispatchWorkflow;
    private readonly IOrderReadModelDirtyQueueService _orderReadModelDirtyQueueService;
    private readonly IOrderReadModelRefreshService _orderReadModelRefreshService;
    private readonly ILogger<OrderIntegrationRequestProcessorService> _logger;
    private readonly TmsDeliveryApiOptions _tmsOptions;

    public OrderIntegrationRequestProcessorService(
        AppDbContext context,
        ITmsDispatchClient tmsDispatchClient,
        IWarehouseAssignmentService warehouseAssignmentService,
        ITmsDispatchWorkflow tmsDispatchWorkflow,
        IOrderReadModelDirtyQueueService orderReadModelDirtyQueueService,
        IOrderReadModelRefreshService orderReadModelRefreshService,
        IOptions<TmsDeliveryApiOptions> tmsOptions,
        ILogger<OrderIntegrationRequestProcessorService> logger)
    {
        _context = context;
        _tmsDispatchClient = tmsDispatchClient;
        _warehouseAssignmentService = warehouseAssignmentService;
        _tmsDispatchWorkflow = tmsDispatchWorkflow;
        _orderReadModelDirtyQueueService = orderReadModelDirtyQueueService;
        _orderReadModelRefreshService = orderReadModelRefreshService;
        _tmsOptions = tmsOptions.Value;
        _logger = logger;
    }

    public async Task<ServiceResult> ProcessSubmitPreparingRequestAsync(int requestId, CancellationToken cancellationToken = default)
    {
        var request = await _context.OrderIntegrationRequests
            .FirstOrDefaultAsync(x => x.Id == requestId, cancellationToken);

        if (request == null)
        {
            return new ServiceResult(ServiceResultType.NotFound, "Integration request not found.");
        }

        if (!await TryClaimRequestAsync(request, cancellationToken))
        {
            var currentState = await _context.OrderIntegrationRequests
                .AsNoTracking()
                .Where(x => x.Id == request.Id)
                .Select(x => x.Status)
                .FirstOrDefaultAsync(cancellationToken);

            if (currentState == OrderIntegrationRequestStatuses.Succeeded)
            {
                return new ServiceResult(ServiceResultType.Success);
            }

            return new ServiceResult(ServiceResultType.ValidationError, "Submit preparing is already in progress.");
        }

        if (request.SubOrderId.HasValue)
        {
            return await ProcessSubOrderSubmitPreparingRequestAsync(request, cancellationToken);
        }

        var message = "Legacy order-level submit preparing is deprecated. Use /api/sub-orders/{id}/prepare/submit.";
        await MarkRequestFailedAsync(request.Id, message, cancellationToken);
        _logger.LogInformation("Rejected legacy submit preparing request {RequestId}: {Message}", request.Id, message);
        return new ServiceResult(ServiceResultType.ValidationError, message);
    }

    public async Task<ServiceResult> ProcessPendingSubmitPreparingRequestsAsync(int batchSize, CancellationToken cancellationToken = default)
    {
        batchSize = Math.Clamp(batchSize, 1, 100);

        var staleThreshold = DateTime.UtcNow.AddMinutes(-ProcessingStaleMinutes);
        var requestIds = await _context.OrderIntegrationRequests
            .AsNoTracking()
            .Where(x =>
                x.RequestType == OrderIntegrationRequestTypes.SubmitPreparing &&
                (
                    x.Status == OrderIntegrationRequestStatuses.Pending ||
                    (x.Status == OrderIntegrationRequestStatuses.Processing && x.LockedAt != null && x.LockedAt <= staleThreshold)
                ))
            .OrderBy(x => x.CreatedAt)
            .Select(x => x.Id)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        foreach (var requestId in requestIds)
        {
            var result = await ProcessSubmitPreparingRequestAsync(requestId, cancellationToken);
            if (!result.IsSuccess)
            {
                _logger.LogWarning(
                    "Processing submit preparing request {RequestId} failed: {Error}",
                    requestId,
                    result.ErrorMessage);
            }
        }

        return new ServiceResult(ServiceResultType.Success);
    }


    private async Task<ServiceResult> ProcessSubOrderSubmitPreparingRequestAsync(
        OrderIntegrationRequest request,
        CancellationToken cancellationToken)
    {
        var payload = DeserializeSubmitSubOrderPreparingPayload(request.PayloadJson);
        if (payload == null)
        {
            await MarkRequestFailedAsync(request.Id, "Submit preparing payload is invalid.", cancellationToken);
            return new ServiceResult(ServiceResultType.ValidationError, "Submit preparing payload is invalid.");
        }

        var subOrderId = request.SubOrderId!.Value;

        var subOrder = await _context.OrderSubOrders
            .AsSplitQuery()
            .Include(x => x.Order)
                .ThenInclude(x => x!.SubOrders)
            .Include(x => x.SubItems)
                .ThenInclude(x => x.OrderItem)
            .Include(x => x.SubItems)
                .ThenInclude(x => x.PrepareLots)
            .FirstOrDefaultAsync(x => x.Id == subOrderId, cancellationToken);

        if (subOrder == null)
        {
            await MarkRequestFailedAsync(request.Id, "SubOrder not found.", cancellationToken);
            return new ServiceResult(ServiceResultType.NotFound, "SubOrder not found.");
        }

        if (subOrder.CurrentStatus == OrderStatusMapper.ToDb(OrderStatus.SHIPMENT) &&
            !string.IsNullOrWhiteSpace(subOrder.TmsOrderNo))
        {
            if (!subOrder.WarehouseAssignedAt.HasValue)
            {
                subOrder.WarehouseAssignedAt = subOrder.PreparingAt ?? DateTime.UtcNow;
            }
            subOrder.TmsDispatchLastError = null;
            subOrder.LastActivityAt = DateTime.UtcNow;
            subOrder.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync(cancellationToken);
            await MarkWarehouseSucceededAsync(request.Id, cancellationToken);
            await MarkTmsSucceededAsync(request.Id, cancellationToken);
            await MarkRequestSucceededAsync(request.Id, cancellationToken);
            await EnqueueOrderRefreshSafelyAsync(subOrder.OrderId, cancellationToken);
            return new ServiceResult(ServiceResultType.Success);
        }

        if (!subOrder.WarehouseAssignedAt.HasValue)
        {
            var warehouseResult = await _warehouseAssignmentService.AssignAsync(subOrder, payload, cancellationToken);
            if (!warehouseResult.IsSuccess)
            {
                await MarkWarehouseRetryAsync(request.Id, warehouseResult.ErrorMessage ?? "Cannot assign material request in Warehouse API.", cancellationToken);
                await MarkRequestRetryAsync(request.Id, warehouseResult.ErrorMessage ?? "Cannot assign material request in Warehouse API.", cancellationToken);
                return warehouseResult;
            }

            subOrder.WarehouseAssignedAt = DateTime.UtcNow;
            subOrder.LastActivityAt = subOrder.WarehouseAssignedAt;
            subOrder.UpdatedAt = DateTime.UtcNow;
            await MarkWarehouseSucceededAsync(request.Id, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);
        }
        else
        {
            _logger.LogInformation(
                "Skipping Warehouse assignment for SubOrder {SubOrderId} because it already succeeded at {WarehouseAssignedAt}.",
                subOrder.Id,
                subOrder.WarehouseAssignedAt);
            await MarkWarehouseSucceededAsync(request.Id, cancellationToken);
        }

        if (_tmsOptions.SkipDispatchOnSubmitPreparing)
        {
            subOrder.CurrentStatus = OrderStatusMapper.ToDb(OrderStatus.SHIPMENT);
            subOrder.TmsOrderNo = null;
            subOrder.TmsDispatchLastError = null;
            subOrder.LastActivityAt = DateTime.UtcNow;
            subOrder.UpdatedAt = DateTime.UtcNow;
            await OrderParentStatusSyncer.SyncAsync(_context, subOrder.OrderId, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);
            await MarkTmsSucceededAsync(request.Id, cancellationToken);
            await MarkRequestSucceededAsync(request.Id, cancellationToken);
            await EnqueueOrderRefreshSafelyAsync(subOrder.OrderId, cancellationToken);
            await RefreshOrderReadModelSafelyAsync(subOrder.OrderId, cancellationToken);
            return new ServiceResult(ServiceResultType.Success);
        }

        var tmsResult = await _tmsDispatchWorkflow.DispatchAsync(subOrder, cancellationToken);
        if (!tmsResult.IsSuccess || tmsResult.Data == null)
        {
            var errorMessage = NormalizeDispatchErrorMessage(
                tmsResult.ErrorMessage,
                "Cannot create delivery order in TMS.");
            subOrder.TmsDispatchLastError = errorMessage;
            subOrder.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync(cancellationToken);
            await MarkTmsRetryAsync(request.Id, errorMessage, cancellationToken);
            await MarkRequestRetryAsync(request.Id, errorMessage, cancellationToken);
            await EnqueueOrderRefreshSafelyAsync(subOrder.OrderId, cancellationToken);
            return new ServiceResult(ServiceResultType.ValidationError, errorMessage);
        }

        subOrder.CurrentStatus = OrderStatusMapper.ToDb(OrderStatus.SHIPMENT);
        subOrder.TmsOrderNo = tmsResult.Data.DispatchRef;
        subOrder.TmsDispatchLastError = null;
        subOrder.LastActivityAt = DateTime.UtcNow;
        subOrder.UpdatedAt = DateTime.UtcNow;
        await OrderParentStatusSyncer.SyncAsync(_context, subOrder.OrderId, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        await MarkTmsSucceededAsync(request.Id, cancellationToken);
        await MarkRequestSucceededAsync(request.Id, cancellationToken);
        await EnqueueOrderRefreshSafelyAsync(subOrder.OrderId, cancellationToken);
        await RefreshOrderReadModelSafelyAsync(subOrder.OrderId, cancellationToken);
        return new ServiceResult(ServiceResultType.Success);
    }

    private static string NormalizeDispatchErrorMessage(string? errorMessage, string fallbackMessage)
    {
        return string.IsNullOrWhiteSpace(errorMessage)
            ? fallbackMessage
            : errorMessage.Trim();
    }

    private static string GetCombinedPickupLocationText(IEnumerable<OrderItem> orderItems)
    {
        var locations = orderItems
            .Select(x => x.PickupLocation)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return string.Join(", ", locations);
    }

    private static SubmitSubOrderPreparingOutboxPayload? DeserializeSubmitSubOrderPreparingPayload(string payloadJson)
    {
        if (string.IsNullOrWhiteSpace(payloadJson))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<SubmitSubOrderPreparingOutboxPayload>(payloadJson, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record OrderStepLogActorSnapshot(
        string RoleName,
        string DepartmentName);
    public Task<ServiceResult> SyncTmsDispatchAsync(int orderId, CancellationToken cancellationToken = default)
    {
        return SyncOrderToTmsAsync(orderId, cancellationToken);
    }
}

