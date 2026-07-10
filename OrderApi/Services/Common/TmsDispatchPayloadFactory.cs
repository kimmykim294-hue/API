using OrderApi.Dtos;
using OrderApi.Domain;
using OrderApi.Models;

namespace OrderApi.Services.Common;

public static class TmsDispatchPayloadFactory
{
    public static TmsDeliveryOrderPayloadDto CreateDeliveryOrder(Order order)
    {
        var subItemLots = order.SubOrders
                .SelectMany(subOrder => subOrder.SubItems
                .SelectMany(subItem => subItem.PrepareLots.Select(lot => new
                {
                    Unit = subItem.Unit,
                    PickupLocation = ResolveTmsPickupLocationCode(
                        lot.PickupLocation,
                        subItem.PickupLocation,
                        subOrder.TransportMode),
                    DropoffStation = ResolveTmsDropLocationCode(
                        subItem.OrderItem,
                        order.Station,
                        order.DropoffStationCode,
                        subOrder.TransportMode),
                    TransportMode = subOrder.TransportMode,
                    LotNo = lot.LotNo,
                    Qty = lot.Qty
                })))
            .Select(x => (x.Unit, x.PickupLocation, x.DropoffStation, x.TransportMode, x.LotNo, x.Qty))
            .ToList();

        return new TmsDeliveryOrderPayloadDto
        {
            OrderRef = order.OrderNo.Trim(),
            ServiceWindow = new TmsDeliveryOrderServiceWindowPayloadDto
            {
                EarliestUtc = null,
                LatestUtc = order.TimeToUse ?? DateTime.UtcNow
            },
            Priority = null,
            Notes = string.Empty,
            RequestedBy = order.CreatedByName,
            RequestedTransportMode = ToTmsTransportMode(subItemLots
                .Select(x => x.TransportMode)
                .FirstOrDefault(x => !string.IsNullOrWhiteSpace(x))),
            SelfManaged = IsSelfManagedTransportMode(subItemLots
                .Select(x => x.TransportMode)
                .FirstOrDefault(x => !string.IsNullOrWhiteSpace(x))),
            Items = subItemLots
                .Select(x => new TmsDeliveryOrderItemPayloadDto
                {
                    ItemId = x.LotNo,
                    Description = string.Empty,
                    PickupLocationCode = x.PickupLocation ?? string.Empty,
                    DropLocationCode = x.DropoffStation ?? string.Empty,
                    LoadUnitProfileCode = x.Unit ?? string.Empty,
                    Dimensions = null,
                    WeightKg = 0.1m,
                    Quantity = new TmsDeliveryOrderQuantityPayloadDto
                    {
                        Value = x.Qty,
                        Uom = x.Unit ?? string.Empty
                    },
                    Hazmat = null,
                    Temperature = null,
                    HandlingInstructions = new List<string> { "FRAGILE" }
                })
                .ToList()
        };
    }

    public static TmsDeliveryOrderPayloadDto CreateDeliveryOrder(OrderSubOrder subOrder)
    {
        var order = subOrder.Order;
        var subItemLots = subOrder.SubItems
                .SelectMany(subItem => subItem.PrepareLots.Select(lot => new
                {
                    Unit = subItem.Unit,
                    PickupLocation = ResolveTmsPickupLocationCode(
                        lot.PickupLocation,
                        subItem.PickupLocation,
                        subOrder.TransportMode),
                    DropoffStation = ResolveTmsDropLocationCode(
                        subItem.OrderItem,
                        order?.Station,
                        order?.DropoffStationCode,
                        subOrder.TransportMode),
                    LotNo = lot.LotNo,
                    Qty = lot.Qty
                }))
            .Select(x => (x.Unit, x.PickupLocation, x.DropoffStation, x.LotNo, x.Qty))
            .ToList();

        return new TmsDeliveryOrderPayloadDto
        {
            OrderRef = subOrder.SubOrderNo.Trim(),
            ServiceWindow = new TmsDeliveryOrderServiceWindowPayloadDto
            {
                EarliestUtc = null,
                LatestUtc = subOrder.TimeToUse ?? order?.TimeToUse ?? DateTime.UtcNow
            },
            Priority = null,
            Notes = string.Empty,
            RequestedBy = string.IsNullOrWhiteSpace(subOrder.PreparingByName)
                ? order?.CreatedByName ?? string.Empty
                : subOrder.PreparingByName,
            RequestedTransportMode = ToTmsTransportMode(subOrder.TransportMode),
            SelfManaged = IsSelfManagedTransportMode(subOrder.TransportMode),
            Items = subItemLots
                .Select(x => new TmsDeliveryOrderItemPayloadDto
                {
                    ItemId = x.LotNo,
                    Description = string.Empty,
                    PickupLocationCode = x.PickupLocation ?? string.Empty,
                    DropLocationCode = x.DropoffStation ?? string.Empty,
                    LoadUnitProfileCode = x.Unit ?? string.Empty,
                    Dimensions = null,
                    WeightKg = 0.1m,
                    Quantity = new TmsDeliveryOrderQuantityPayloadDto
                    {
                        Value = x.Qty,
                        Uom = x.Unit ?? string.Empty
                    },
                    Hazmat = null,
                    Temperature = null,
                    HandlingInstructions = new List<string> { "FRAGILE" }
                })
                .ToList()
        };
    }

    private static string? ToTmsTransportMode(string? value)
    {
        return TransportMode.Normalize(value) switch
        {
            TransportMode.Amr => TransportMode.Amr,
            TransportMode.Manual => TransportMode.Manual,
            TransportMode.Fleet => TransportMode.Fleet,
            _ => string.IsNullOrWhiteSpace(value) ? null : value.Trim()
        };
    }

    private static string? ResolveTmsPickupLocationCode(
        string? lotPickupLocation,
        string? itemPickupLocation,
        string? transportMode)
    {
        var resolvedLocationCode = FirstFilled(lotPickupLocation, itemPickupLocation);
        return NormalizePickupLocationCode(resolvedLocationCode);
    }

    private static string ResolveTmsDropLocationCode(
        OrderItem? orderItem,
        string? fallbackStation,
        string? fallbackDropoffStationCode,
        string? transportMode)
    {
        if (string.Equals(TransportMode.Normalize(transportMode), TransportMode.Amr, StringComparison.OrdinalIgnoreCase))
        {
            return FirstFilled(orderItem?.Station, fallbackStation, orderItem?.DropoffStation, fallbackDropoffStationCode)
                ?? string.Empty;
        }

        if (IsManualOrFleetTransportMode(transportMode) &&
            orderItem != null &&
            !string.IsNullOrWhiteSpace(orderItem.DropoffStationCode))
        {
            return orderItem.DropoffStationCode.Trim();
        }

        if (IsManualOrFleetTransportMode(transportMode) &&
            !string.IsNullOrWhiteSpace(fallbackDropoffStationCode))
        {
            return fallbackDropoffStationCode.Trim();
        }

        if (orderItem != null && !string.IsNullOrWhiteSpace(orderItem.DropoffStation))
        {
            return orderItem.DropoffStation.Trim();
        }

        if (orderItem != null && !string.IsNullOrWhiteSpace(orderItem.Station))
        {
            return orderItem.Station.Trim();
        }

        return string.IsNullOrWhiteSpace(fallbackStation)
            ? string.Empty
            : fallbackStation.Trim();
    }

    private static bool IsManualOrFleetTransportMode(string? transportMode)
    {
        var normalized = TransportMode.Normalize(transportMode);
        return normalized is TransportMode.Manual or TransportMode.Fleet;
    }

    private static bool IsSelfManagedTransportMode(string? transportMode)
    {
        return IsManualOrFleetTransportMode(transportMode);
    }

    private static string? FirstFilled(params string?[] values) =>
        values
            .Select(value => value?.Trim())
            .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));

    private static string? NormalizePickupLocationCode(string? pickupLocationCode)
    {
        return pickupLocationCode?.Trim() switch
        {
            "WIP_Area" => "LOC-000166",
            "Busrun_Area" => "LOC-000167",
            var value when string.IsNullOrWhiteSpace(value) => null,
            var value => value
        };
    }
}
