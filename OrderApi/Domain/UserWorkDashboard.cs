namespace OrderApi.Domain;

public static class UserWorkRoleGroup
{
    public const string Production = "Production";
    public const string Wip = "WIP";
    public const string Warehouse = "Warehouse";
    public const string Busrun = "Busrun";
    public const string Smt = "SMT";
    public const string Ptm = "PTM";
    public const string ManualDelivery = "ManualDelivery";
    public const string System = "System";
    public const string Other = "Other";
}

public static class UserWorkMetricType
{
    public const string CreateOrder = "CreateOrder";
    public const string CancelOrder = "CancelOrder";
    public const string CompleteOrder = "CompleteOrder";
    public const string NotCompleteAfterArrive = "NotCompleteAfterArrive";
    public const string ConfirmOrder = "ConfirmOrder";
    public const string PreparingOrder = "PreparingOrder";
    public const string ShipmentOrder = "ShipmentOrder";
    public const string CompleteOnTime = "CompleteOnTime";
    public const string CompleteLate = "CompleteLate";
    public const string ManualShipment = "ManualShipment";
}

public static class UserWorkSegmentStatus
{
    public const string Done = "Done";
    public const string OnTime = "OnTime";
    public const string Late = "Late";
    public const string Pending = "Pending";
}
