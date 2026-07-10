namespace OrderApi.Domain;

public static class OrderIntegrationRequestTypes
{
    public const string SubmitPreparing = "SUBMIT_PREPARING";
}

public static class OrderIntegrationRequestStatuses
{
    public const string Pending = "PENDING";
    public const string Processing = "PROCESSING";
    public const string Succeeded = "SUCCEEDED";
    public const string Failed = "FAILED";
}
