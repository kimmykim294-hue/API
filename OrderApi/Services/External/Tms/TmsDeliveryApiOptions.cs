namespace OrderApi.Services.External.Tms;

public class TmsDeliveryApiOptions
{
    public string BaseUrl { get; set; } = string.Empty;
    public string DeliveryOrdersEndpoint { get; set; } = "/api/v1/delivery-orders/upstream";
    public int TimeoutSeconds { get; set; } = 10;
    public bool SkipDispatchOnSubmitPreparing { get; set; }
    public string AuthorizationToken { get; set; } = string.Empty;
}
