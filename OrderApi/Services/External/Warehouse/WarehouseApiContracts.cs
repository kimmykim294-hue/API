using System.Text.Json.Serialization;
using System.Text.Json;

namespace OrderApi.Services.External.Warehouse;

public sealed class WarehouseLotsPageApiResponse
{
    [JsonPropertyName("page")]
    public int Page { get; set; }

    [JsonPropertyName("pageSize")]
    public int PageSize { get; set; }

    [JsonPropertyName("total")]
    public int Total { get; set; }

    [JsonPropertyName("totalPages")]
    public int TotalPages { get; set; }

    [JsonPropertyName("totalAvailable")]
    public decimal TotalAvailable { get; set; }

    [JsonPropertyName("data")]
    public List<WarehouseLotApiItem>? Data { get; set; }
}

public sealed class WarehouseMasterWorkOrdersApiResponse
{
    [JsonPropertyName("total")]
    public int Total { get; set; }

    [JsonPropertyName("page")]
    public int Page { get; set; }

    [JsonPropertyName("pageSize")]
    public int PageSize { get; set; }

    [JsonPropertyName("data")]
    public List<WarehouseMasterWorkOrderApiItem>? Data { get; set; }
}

public sealed class WarehouseMasterWorkOrderApiItem
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("moNumber")]
    public string? MoNumber { get; set; }

    [JsonPropertyName("modelName")]
    public string? ModelName { get; set; }

    [JsonPropertyName("lineName")]
    public string? LineName { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }
}

public sealed class WarehouseMasterLocationsApiResponse
{
    [JsonPropertyName("total")]
    public int Total { get; set; }

    [JsonPropertyName("page")]
    public int Page { get; set; }

    [JsonPropertyName("pageSize")]
    public int PageSize { get; set; }

    [JsonPropertyName("data")]
    public List<WarehouseMasterLocationApiItem>? Data { get; set; }
}

public sealed class WarehouseMasterLocationApiItem
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("locationCode")]
    public string? LocationCode { get; set; }

    [JsonPropertyName("type")]
    public int? Type { get; set; }

    [JsonPropertyName("typeName")]
    public string? TypeName { get; set; }

    [JsonPropertyName("isActive")]
    public bool IsActive { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    public string? GetLocationCode() => string.IsNullOrWhiteSpace(LocationCode) ? null : LocationCode.Trim();
}

public sealed class WarehouseStockSummaryApiResponse
{
    [JsonPropertyName("page")]
    public int Page { get; set; }

    [JsonPropertyName("pageSize")]
    public int PageSize { get; set; }

    [JsonPropertyName("total")]
    public int Total { get; set; }

    [JsonPropertyName("totalPages")]
    public int TotalPages { get; set; }

    [JsonPropertyName("totalAvailable")]
    public decimal TotalAvailable { get; set; }

    [JsonPropertyName("data")]
    public List<WarehouseLotApiItem>? Data { get; set; }
}

public sealed class WarehouseStockLotDetailApiItem
{
    [JsonPropertyName("lotNo")]
    public string? LotNo { get; set; }

    [JsonPropertyName("locationId")]
    public int? LocationId { get; set; }

    [JsonPropertyName("locationCode")]
    public string? LocationCode { get; set; }

    [JsonPropertyName("locationType")]
    public string? LocationType { get; set; }

    [JsonPropertyName("onHandQty")]
    public decimal? OnHandQty { get; set; }

    [JsonPropertyName("reservedQty")]
    public decimal? ReservedQty { get; set; }

    [JsonPropertyName("consumedQty")]
    public decimal? ConsumedQty { get; set; }

    [JsonPropertyName("available")]
    public decimal? AvailableQty { get; set; }
}

public sealed class WarehouseInventoryLotsApiRequest
{
    [JsonPropertyName("partNo")]
    public string PartNo { get; set; } = string.Empty;

    [JsonPropertyName("workOrder")]
    public string WorkOrder { get; set; } = string.Empty;

    [JsonPropertyName("locationType")]
    public string LocationType { get; set; } = string.Empty;

    [JsonPropertyName("availableOnly")]
    public bool AvailableOnly { get; set; }
}

public sealed class WarehouseGetStockSummaryApiRequest
{
    [JsonPropertyName("locationType")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LocationType { get; set; }

    [JsonPropertyName("workOrder")]
    public string WorkOrder { get; set; } = string.Empty;
}

public sealed class WarehouseMaterialRequestsApiRequest
{
    [JsonPropertyName("items")]
    public List<WarehouseMaterialRequestApiItem> Items { get; set; } = new();
}

public sealed class WarehouseMaterialRequestApiItem
{
    [JsonPropertyName("workOrderNo")]
    public string WorkOrderNo { get; set; } = string.Empty;

    [JsonPropertyName("partNo")]
    public string PartNo { get; set; } = string.Empty;

    [JsonPropertyName("quantity")]
    public decimal Quantity { get; set; }

    [JsonPropertyName("reserveLocationId")]
    public int ReserveLocationId { get; set; }

    [JsonPropertyName("reserveLocation")]
    public string ReserveLocation { get; set; } = string.Empty;
}

public sealed class WarehouseMaterialRequestsApiResponse
{
    [JsonPropertyName("message")]
    public string? Message { get; set; }

    [JsonPropertyName("requests")]
    public List<WarehouseMaterialRequestApiResponseItem>? Requests { get; set; }
}

public sealed class WarehouseMaterialRequestApiResponseItem
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("workOrderId")]
    public int WorkOrderId { get; set; }

    [JsonPropertyName("itemId")]
    public int ItemId { get; set; }

    [JsonPropertyName("requestQty")]
    public decimal RequestQty { get; set; }
}

public sealed class WarehouseLotChangeStatusApiRequest
{
    [JsonPropertyName("lotNo")]
    public string LotNo { get; set; } = string.Empty;

    [JsonPropertyName("newStatus")]
    public int NewStatus { get; set; }
}

public sealed class WarehouseLotChangeStatusApiResponse
{
    [JsonPropertyName("message")]
    public string? Message { get; set; }

    [JsonPropertyName("lot")]
    public string? Lot { get; set; }

    [JsonPropertyName("oldStatus")]
    public int OldStatus { get; set; }

    [JsonPropertyName("newStatus")]
    public int NewStatus { get; set; }
}

public sealed class WarehouseMaterialRequestAssignApiRequest
{
    [JsonPropertyName("commands")]
    public List<WarehouseMaterialRequestAssignCommandApiItem> Commands { get; set; } = new();

    [JsonPropertyName("options")]
    public WarehouseMaterialRequestAssignOptionsApiRequest Options { get; set; } = new();
}

public sealed class WarehouseMaterialRequestAssignCommandApiItem
{
    [JsonPropertyName("materialRequestId")]
    public int MaterialRequestId { get; set; }

    [JsonPropertyName("lots")]
    public List<WarehouseMaterialRequestAssignLotApiItem> Lots { get; set; } = new();

    [JsonPropertyName("linkOrderNo")]
    public string LinkOrderNo { get; set; } = string.Empty;
}

public sealed class WarehouseMaterialRequestAssignLotApiItem
{
    [JsonPropertyName("lotNo")]
    public string LotNo { get; set; } = string.Empty;

    [JsonPropertyName("quantity")]
    public decimal Quantity { get; set; }
}

public sealed class WarehouseMaterialRequestAssignImageApiItem
{
    [JsonIgnore]
    public byte[] Content { get; set; } = [];

    [JsonIgnore]
    public string? ContentType { get; set; }

    [JsonIgnore]
    public string FileName { get; set; } = string.Empty;
}

public sealed class WarehouseMaterialRequestAssignOptionsApiRequest
{
    [JsonPropertyName("skipGpsValidation")]
    public bool SkipGpsValidation { get; set; }

    [JsonPropertyName("skipPrintedValidation")]
    public bool SkipPrintedValidation { get; set; }

    [JsonPropertyName("skipWorkOrderValidation")]
    public bool SkipWorkOrderValidation { get; set; }

    [JsonPropertyName("skipLocationValidation")]
    public bool SkipLocationValidation { get; set; }

    [JsonPropertyName("skipLotDuplicateValidation")]
    public bool SkipLotDuplicateValidation { get; set; }

    [JsonPropertyName("skipReservedLotValidation")]
    public bool SkipReservedLotValidation { get; set; }

    [JsonPropertyName("skipManualLotValidation")]
    public bool SkipManualLotValidation { get; set; }

    [JsonPropertyName("skipUniquenIdValidation")]
    public bool SkipUniquenIdValidation { get; set; }

    [JsonPropertyName("skipUploadImagesValidation")]
    public bool SkipUploadImagesValidation { get; set; }
}

public sealed class WarehouseMaterialRequestAssignApiResponse
{
    [JsonPropertyName("message")]
    public string? Message { get; set; }

    [JsonPropertyName("totalLots")]
    public int TotalLots { get; set; }

    [JsonPropertyName("totalQty")]
    public decimal TotalQty { get; set; }
}

public sealed class WarehouseLotDetailApiResponse
{
    [JsonPropertyName("lotNo")]
    public string? LotNo { get; set; }

    [JsonPropertyName("partNo")]
    public string? PartNo { get; set; }

    [JsonPropertyName("workOrder")]
    public string? WorkOrder { get; set; }

    [JsonPropertyName("modelName")]
    public string? ModelName { get; set; }

    [JsonPropertyName("lineName")]
    public string? LineName { get; set; }

    [JsonPropertyName("location")]
    public string? Location { get; set; }

    [JsonPropertyName("locationCode")]
    public string? LocationCode { get; set; }

    [JsonPropertyName("onHandQty")]
    public decimal? OnHandQty { get; set; }

    [JsonPropertyName("reservedQty")]
    public decimal? ReservedQty { get; set; }

    [JsonPropertyName("consumedQty")]
    public decimal? ConsumedQty { get; set; }

    [JsonPropertyName("available")]
    public decimal? AvailableQty { get; set; }
}

public sealed class WarehouseReservationsPageApiResponse
{
    [JsonPropertyName("page")]
    public int? Page { get; set; }

    [JsonPropertyName("totalPages")]
    public int? TotalPages { get; set; }

    [JsonPropertyName("data")]
    public List<WarehouseReservationApiItem>? Data { get; set; }
}

public sealed class WarehouseReservationApiItem
{
    [JsonPropertyName("reservationId")]
    public JsonElement? ReservationId { get; set; }

    [JsonPropertyName("lotNo")]
    public string? LotNo { get; set; }

    [JsonPropertyName("locationCode")]
    public string? LocationCode { get; set; }

    [JsonPropertyName("location")]
    public string? Location { get; set; }

    [JsonPropertyName("linkOrderNo")]
    public string? LinkOrderNo { get; set; }

    public string? GetReservationId() => WarehouseJsonValueReader.GetString(ReservationId);

    public string? GetResolvedLocationCode()
    {
        var value = !string.IsNullOrWhiteSpace(LocationCode) ? LocationCode : Location;
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}

public sealed class WarehouseLotApiItem
{
    [JsonPropertyName("lotNo")]
    public string? LotNo { get; set; }

    [JsonPropertyName("partNo")]
    public string? PartNo { get; set; }

    [JsonPropertyName("itemPartNo")]
    public string? ItemPartNo { get; set; }

    [JsonPropertyName("workOrder")]
    public string? WorkOrder { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("unit")]
    public string? Unit { get; set; }

    [JsonPropertyName("onHandQty")]
    public decimal? OnHandQty { get; set; }

    [JsonPropertyName("totalOnHand")]
    public decimal? TotalOnHandQty { get; set; }

    [JsonPropertyName("reservedQty")]
    public decimal? ReservedQty { get; set; }

    [JsonPropertyName("totalReserved")]
    public decimal? TotalReservedQty { get; set; }

    [JsonPropertyName("reserved")]
    public decimal? ReservedQtyAlt { get; set; }

    [JsonPropertyName("consumedQty")]
    public decimal? ConsumedQty { get; set; }

    [JsonPropertyName("totalConsumed")]
    public decimal? TotalConsumedQty { get; set; }

    [JsonPropertyName("available")]
    public decimal? AvailableQty { get; set; }

    [JsonPropertyName("totalWeight")]
    public decimal? TotalWeight { get; set; }

    [JsonPropertyName("location")]
    public string? Location { get; set; }

    [JsonPropertyName("locationType")]
    public string? LocationType { get; set; }

    [JsonPropertyName("lotCount")]
    public int? LotCount { get; set; }

    [JsonPropertyName("lotDetails")]
    public List<WarehouseStockLotDetailApiItem>? LotDetails { get; set; }

    public string? GetPartNo()
    {
        var value = !string.IsNullOrWhiteSpace(PartNo) ? PartNo : ItemPartNo;
        return value?.Trim();
    }

    public decimal GetOnHandQty() => OnHandQty ?? TotalOnHandQty ?? 0m;

    public decimal GetReservedQty() => ReservedQty ?? TotalReservedQty ?? ReservedQtyAlt ?? 0m;

    public decimal GetConsumedQty() => ConsumedQty ?? TotalConsumedQty ?? 0m;

    public decimal GetAvailableQty() => AvailableQty ?? (GetOnHandQty() - GetReservedQty() - GetConsumedQty());

    public decimal GetTotalWeight() => TotalWeight ?? 0m;

    public int GetLotCount() => LotCount ?? 0;

    public IReadOnlyList<WarehouseStockLotDetailApiItem> GetLotDetails()
        => LotDetails ?? [];
}

public sealed class WarehouseReserveApiRequest
{
    [JsonPropertyName("orderNo")]
    public string OrderNo { get; set; } = string.Empty;

    [JsonPropertyName("items")]
    public List<WarehouseReserveApiRequestItem> Items { get; set; } = new();
}

public sealed class WarehouseReserveApiRequestItem
{
    [JsonPropertyName("partNo")]
    public string PartNo { get; set; } = string.Empty;

    [JsonPropertyName("workOrderNo")]
    public string WorkOrderNo { get; set; } = string.Empty;

    [JsonPropertyName("quantity")]
    public decimal Quantity { get; set; }

    [JsonPropertyName("locationId")]
    public int LocationId { get; set; }

    [JsonPropertyName("lineCode")]
    public string LineCode { get; set; } = string.Empty;

    [JsonPropertyName("linkOrderNo")]
    public string LinkOrderNo { get; set; } = string.Empty;
}

public sealed class WarehouseReserveApiResponseItem
{
    [JsonPropertyName("reservationId")]
    public JsonElement? ReservationId { get; set; }

    [JsonPropertyName("partNo")]
    public string? PartNo { get; set; }

    [JsonPropertyName("lotNo")]
    public string? LotNo { get; set; }

    [JsonPropertyName("reserved")]
    public decimal? Reserved { get; set; }

    [JsonPropertyName("quantity")]
    public decimal? Quantity { get; set; }

    [JsonPropertyName("fromLocation")]
    public WarehouseLocationReferenceApiItem? FromLocation { get; set; }

    [JsonPropertyName("toLocation")]
    public WarehouseLocationReferenceApiItem? ToLocation { get; set; }

    public string? GetReservationId() => WarehouseJsonValueReader.GetString(ReservationId);

    public decimal GetReservedQty() => Reserved ?? Quantity ?? 0m;
}

public sealed class WarehouseReserveApiResponse
{
    [JsonPropertyName("reservationId")]
    public JsonElement? ReservationId { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }

    [JsonPropertyName("reservedItems")]
    public List<WarehouseReserveApiResponseItem>? ReservedItems { get; set; }

    public string? GetReservationId() => WarehouseJsonValueReader.GetString(ReservationId);
}

public sealed class WarehouseTransferApiRequest
{
    [JsonPropertyName("items")]
    public List<WarehouseTransferApiRequestItem> Items { get; set; } = new();

    [JsonPropertyName("options")]
    public WarehouseTransferApiOptions Options { get; set; } = new();
}

public sealed class WarehouseTransferApiRequestItem
{
    [JsonPropertyName("lotNo")]
    public string LotNo { get; set; } = string.Empty;

    [JsonPropertyName("quantity")]
    public decimal Quantity { get; set; }

    [JsonPropertyName("newLocationId")]
    public int NewLocationId { get; set; }
}

public sealed class WarehouseTransferApiResponse
{
    public bool? Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? RawResponse { get; set; }
}

public sealed class WarehouseTransferApiOptions
{
    [JsonPropertyName("skipGpsValidation")]
    public bool SkipGpsValidation { get; set; } = true;

    [JsonPropertyName("skipPrintedValidation")]
    public bool SkipPrintedValidation { get; set; } = true;

    [JsonPropertyName("skipWorkOrderValidation")]
    public bool SkipWorkOrderValidation { get; set; } = true;

    [JsonPropertyName("skipLocationValidation")]
    public bool SkipLocationValidation { get; set; } = true;

    [JsonPropertyName("skipLotDuplicateValidation")]
    public bool SkipLotDuplicateValidation { get; set; } = true;

    [JsonPropertyName("skipReservedLotValidation")]
    public bool SkipReservedLotValidation { get; set; } = true;

    [JsonPropertyName("skipManualLotValidation")]
    public bool SkipManualLotValidation { get; set; } = true;
}

public sealed class WarehouseLocationReferenceApiItem
{
    [JsonPropertyName("id")]
    public int? Id { get; set; }

    [JsonPropertyName("code")]
    public string? Code { get; set; }

    [JsonPropertyName("type")]
    public string? Type { get; set; }
}

public sealed class WarehouseReleaseReservationApiResponse
{
    public string Message { get; set; } = string.Empty;
    public string? RawResponse { get; set; }
}

internal static class WarehouseJsonValueReader
{
    public static string? GetString(JsonElement? value)
    {
        if (value == null)
        {
            return null;
        }

        var element = value.Value;
        return element.ValueKind switch
        {
            JsonValueKind.String => element.GetString()?.Trim(),
            JsonValueKind.Number => element.GetRawText().Trim(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null
        };
    }
}
