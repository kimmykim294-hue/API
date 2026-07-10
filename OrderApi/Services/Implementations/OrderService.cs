using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Npgsql;
using OrderApi.Data;
using OrderApi.Domain;
using OrderApi.Dtos;
using OrderApi.Models;
using OrderApi.Realtime;
using OrderApi.Services.Common;
using OrderApi.Services.External.Warehouse;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public partial class OrderService : IOrderService
{
    private const string OrderNoSequenceName = "OrderNoSequence";
    private const string CreateOrderIdempotencyHeaderName = "Idempotency-Key";
    private const string OrderCreateIdempotencyInProgress = "IN_PROGRESS";
    private const string OrderCreateIdempotencyCompleted = "COMPLETED";
    private const string OrderCreateIdempotencyFailed = "FAILED";
    private const int OrderCreateIdempotencyStaleMinutes = 5;
    private const string WarehouseMaterialRequestSyncPending = "Pending";
    private const string WarehouseMaterialRequestSyncProcessing = "Processing";
    private const string WarehouseMaterialRequestSyncSucceeded = "Succeeded";
    private const string WarehouseMaterialRequestSyncFailed = "Failed";
    private const int BroadOrderSearchMinimumLength = 3;
    private static readonly TimeZoneInfo BangkokTimeZone = ResolveBangkokTimeZone();
    private static readonly OrderStatus[] ActiveOrderStatuses =
    {
        OrderStatus.PENDING,
        OrderStatus.SHIPMENT,
        OrderStatus.SHIPMENT_PARTIAL,
        OrderStatus.COMPLETE,
        OrderStatus.CANCEL,
    };
    private readonly AppDbContext _context;
    private readonly IWarehouseStockService _warehouseStockService;
    private readonly IWarehouseApiClient _warehouseApiClient;
    private readonly IOrderReadModelDirtyQueueService _orderReadModelDirtyQueueService;
    private readonly IOrderReadModelRefreshService _orderReadModelRefreshService;
    private readonly IOrderIntegrationRequestProcessorService _orderIntegrationRequestProcessorService;
    private readonly IOrderSubOrderService _orderSubOrderService;
    private readonly ITmsDispatchClient _tmsDispatchClient;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IAccessPolicyService _accessPolicyService;
    private readonly IRealtimePublisher _realtimePublisher;
    private readonly ILogger<OrderService> _logger;

    public OrderService(
        AppDbContext context,
        IWarehouseStockService warehouseStockService,
        IWarehouseApiClient warehouseApiClient,
        IOrderReadModelDirtyQueueService orderReadModelDirtyQueueService,
        IOrderReadModelRefreshService orderReadModelRefreshService,
        IOrderIntegrationRequestProcessorService orderIntegrationRequestProcessorService,
        IOrderSubOrderService orderSubOrderService,
        ITmsDispatchClient tmsDispatchClient,
        IHttpContextAccessor httpContextAccessor,
        IAccessPolicyService accessPolicyService,
        IRealtimePublisher realtimePublisher,
        ILogger<OrderService> logger)
    {
        _context = context;
        _warehouseStockService = warehouseStockService;
        _warehouseApiClient = warehouseApiClient;
        _orderReadModelDirtyQueueService = orderReadModelDirtyQueueService;
        _orderReadModelRefreshService = orderReadModelRefreshService;
        _orderIntegrationRequestProcessorService = orderIntegrationRequestProcessorService;
        _orderSubOrderService = orderSubOrderService;
        _tmsDispatchClient = tmsDispatchClient;
        _httpContextAccessor = httpContextAccessor;
        _accessPolicyService = accessPolicyService;
        _realtimePublisher = realtimePublisher;
        _logger = logger;
    }

    private CreateOrderResponseDto BuildCreateOrderResponse(
        Order order,
        IEnumerable<OrderItem> orderItems,
        string? operationMessage,
        IReadOnlyDictionary<string, string>? reservedLotLocations = null,
        IReadOnlyDictionary<string, string>? pickupLocationNamesByWarehouseLocationCode = null)
    {
        var effectiveCurrentStatus = GetEffectiveOrderStatus(order);
        var alertState = OrderTimingCalculator.CalculateTimeToUseAlertState(
            order.TimeToUse,
            effectiveCurrentStatus,
            null);

        return new CreateOrderResponseDto
        {
            Id = order.Id,
            OrderNo = order.OrderNo,
            Line = order.Line,
            WONo = order.WONo,
            Model = order.Model,
            OrderType = OrderType.Normalize(order.OrderType),
            IdDropoffStation = order.IdDropoffStation,
            DropoffStation = order.DropoffStation,
            DropoffStationCode = order.DropoffStationCode,
            Station = order.Station,
            TimeToUse = order.TimeToUse,
            TimeToUseMinutesLeft = alertState.MinutesLeft,
            TimeToUseAlertLevel = alertState.AlertLevel,
            IsLateNow = alertState.IsLateNow,
            WasLate = alertState.WasLate,
            LateAt = alertState.LateAt,
            CreatedByName = order.CreatedByName,
            CurrentStatus = NormalizeParentOrderStatus(effectiveCurrentStatus),
            ProgressPercent = OrderApi.Services.Common.OrderProgressCalculator.CalculateOrderProgress(order.SubOrders),
            CreatedAt = order.CreatedAt,
            TMSOrderNo = string.IsNullOrWhiteSpace(order.TmsOrderNo) ? null : order.TmsOrderNo,
            WarehouseMaterialRequestSyncStatus = order.WarehouseMaterialRequestSyncStatus,
            WarehouseMaterialRequestSyncAttemptCount = order.WarehouseMaterialRequestSyncAttemptCount,
            WarehouseMaterialRequestSyncLastError = order.WarehouseMaterialRequestSyncLastError,
            WarehouseMaterialRequestSyncLastAttemptAt = order.WarehouseMaterialRequestSyncLastAttemptAt,
            OrderItems = orderItems.Select(x => new CreateOrderItemResponseDto
            {
                Id = x.Id,
                OrderId = x.OrderId,
                WorkOrderMaterialId = x.WorkOrderMaterialSnapshotId,
                MaterialRequestId = x.MaterialRequestId,
                MaterialNo = x.MaterialNo,
                MaterialDes = x.MaterialDes,
                Unit = x.Unit,
                LoadType = x.LoadType,
                LocationType = x.LocationType,
                PickupLocation = x.PickupLocation,
                DropoffStation = x.DropoffStation,
                DropoffStationCode = x.DropoffStationCode,
                Station = x.Station,
                QtyRequest = x.QtyRequest,
                QtyPrepare = x.QtyPrepare,
                BoxQty = x.BoxQty,
                QtyReceive = GetEffectiveQtyReceive(x.SubItems, x.QtyReceive),
                PrepareReason = string.IsNullOrWhiteSpace(x.PrepareReason) ? null : x.PrepareReason,
                ReservedLots = MapReservedLots(x, reservedLotLocations, pickupLocationNamesByWarehouseLocationCode),
                Lots = MapPrepareLots(x.SubItems.SelectMany(si => si.PrepareLots))
            }).ToList(),
            SubOrders = MapSubOrders(order.SubOrders, order.TimeToUse),
            ReserveMessage = operationMessage
        };
    }
}

