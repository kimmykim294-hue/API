namespace OrderApi.Dtos;

public class OrderStepLogResponseDto
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int? SubOrderId { get; set; }
    public string? SubOrderNo { get; set; }

    public string StepName { get; set; } = "";
    public string ActionStatus { get; set; } = "";

    public DateTime? ActionAt { get; set; }

    public int? ActionByUserId { get; set; }
    public string ActionByAuthUserKey { get; set; } = "";
    public string ActionByName { get; set; } = "";
    public string ActionByRoleName { get; set; } = "";
    public string ActionByDepartmentName { get; set; } = "";

    public string? DeliveryType { get; set; }
    public string? PickupLocation { get; set; }
    public string? DropoffLocation { get; set; }

    public DateTime? ArriveAt { get; set; }

    public string? CancelReason { get; set; }
    public string? RejectReason { get; set; }
    public string? PartialReason { get; set; }
}
