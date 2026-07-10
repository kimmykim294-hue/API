namespace OrderApi.Services.External.Warehouse;

public class WarehouseApiOptions
{
    public string BaseUrl { get; set; } = string.Empty;
    public bool IgnoreSslErrors { get; set; }
    public string OnHandEndpoint { get; set; } = string.Empty;
    public string MasterWorkOrdersEndpoint { get; set; } = string.Empty;
    public int MasterWorkOrdersPageSize { get; set; } = 100;
    public string MasterLocationsEndpoint { get; set; } = string.Empty;
    public int MasterLocationsPageSize { get; set; } = 200;
    public string GetStockSummaryEndpoint { get; set; } = string.Empty;
    public string InventoryLotsEndpoint { get; set; } = string.Empty;
    public string MaterialRequestsEndpoint { get; set; } = "/material-requests";
    public string MaterialRequestsAssignEndpoint { get; set; } = "/material-requests/assign";
    public string LotChangeStatusEndpoint { get; set; } = "/inventory/lot/change-status";
    public string GetStockSummaryLocationType { get; set; } = "Warehouse";
    public int StockSummaryMaxConcurrency { get; set; } = 4;
    public string LotEndpoint { get; set; } = string.Empty;
    public string ReservationsEndpoint { get; set; } = string.Empty;
    public string ReserveEndpoint { get; set; } = string.Empty;
    public string ReleaseReservationEndpoint { get; set; } = string.Empty;
    public string TransferEndpoint { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 5;
    public int MaxRetryAttempts { get; set; } = 2;
    public int RetryDelayMilliseconds { get; set; } = 250;
}
