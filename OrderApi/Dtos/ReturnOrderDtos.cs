namespace OrderApi.Dtos;

public class CreateReturnOrderDto
{
    public List<string> LotNos { get; set; } = new();

    public string PickupReturn { get; set; } = string.Empty;

    public int DropoffReturnId { get; set; }

    public string DropoffReturn { get; set; } = string.Empty;

    public DateTime? TimeToUseReturn { get; set; }

    public string? ReasonReturn { get; set; }

    public SubmitSubOrderPreparingOptionsDto? Options { get; set; }
}

public class CreateReturnOrderFormDto
{
    public string? RequestJson { get; set; }

    public List<IFormFile>? Images { get; set; }
}

public class ReturnOrderResponseDto
{
    public int Id { get; set; }

    public string ReturnNo { get; set; } = string.Empty;

    public string PickupReturn { get; set; } = string.Empty;

    public string DropoffReturn { get; set; } = string.Empty;

    public DateTime? TimeToUseReturn { get; set; }

    public string? ReasonReturn { get; set; }

    public string CurrentStatus { get; set; } = string.Empty;

    public string ExternalSyncStatus { get; set; } = string.Empty;

    public string ExternalSyncStep { get; set; } = string.Empty;

    public string? ExternalSyncError { get; set; }

    public int ExternalSyncAttemptCount { get; set; }

    public DateTime? ExternalSyncLastAttemptAt { get; set; }

    public DateTime? WarehouseAssignedAt { get; set; }

    public string CreatedReturnByName { get; set; } = string.Empty;

    public DateTime CreatedReturnAt { get; set; }

    public List<ReturnOrderLotResponseDto> Lots { get; set; } = new();
}

public class ReturnOrderListItemDto
{
    public int Id { get; set; }

    public string ReturnNo { get; set; } = string.Empty;

    public string PickupReturn { get; set; } = string.Empty;

    public string DropoffReturn { get; set; } = string.Empty;

    public DateTime? TimeToUseReturn { get; set; }

    public string? ReasonReturn { get; set; }

    public string CurrentStatus { get; set; } = string.Empty;

    public int ProgressPercent { get; set; }

    public string ExternalSyncStatus { get; set; } = string.Empty;

    public string ExternalSyncStep { get; set; } = string.Empty;

    public string? ExternalSyncError { get; set; }

    public int ExternalSyncAttemptCount { get; set; }

    public DateTime? ExternalSyncLastAttemptAt { get; set; }

    public DateTime? WarehouseAssignedAt { get; set; }
}

public class ReturnOrderTodayListItemDto
{
    public int Id { get; set; }

    public string ReturnNo { get; set; } = string.Empty;

    public string PickupReturn { get; set; } = string.Empty;

    public string DropoffReturn { get; set; } = string.Empty;

    public DateTime? TimeToUseReturn { get; set; }

    public int? TimeToUseMinutesLeft { get; set; }

    public string TimeToUseAlertLevel { get; set; } = "NORMAL";

    public bool IsLateNow { get; set; }

    public bool WasLate { get; set; }

    public DateTime? LateAt { get; set; }

    public string? ReasonReturn { get; set; }

    public string CurrentStatus { get; set; } = string.Empty;

    public int ProgressPercent { get; set; }

    public string ExternalSyncStatus { get; set; } = string.Empty;

    public string ExternalSyncStep { get; set; } = string.Empty;

    public string? ExternalSyncError { get; set; }

    public int ExternalSyncAttemptCount { get; set; }

    public DateTime? ExternalSyncLastAttemptAt { get; set; }

    public DateTime? WarehouseAssignedAt { get; set; }
}

public class ReturnOrderSummaryDto
{
    public int Total { get; set; }

    public int Today { get; set; }

    public List<OrderStatusCountDto> StatusCounts { get; set; } = new();
}

public class ReturnOrderLotResponseDto
{
    public int Id { get; set; }

    public int OriginalPrepareLotId { get; set; }

    public string LotNo { get; set; } = string.Empty;

    public string PartNo { get; set; } = string.Empty;

    public decimal Qty { get; set; }

    public string? Location { get; set; }

    public string? Status { get; set; }

    public string? WorkOrderNo { get; set; }
}
