using System.ComponentModel.DataAnnotations;

namespace OrderApi.Models;

public class ReturnOrder
{
    public int Id { get; set; }

    [Required]
    public string ReturnNo { get; set; } = string.Empty;

    public string PickupReturn { get; set; } = string.Empty;

    public int DropoffReturnId { get; set; }

    public string DropoffReturn { get; set; } = string.Empty;

    public DateTime? TimeToUseReturn { get; set; }

    public string? ReasonReturn { get; set; }

    public string CurrentStatus { get; set; } = "PENDING";

    public string ExternalSyncStatus { get; set; } = "PENDING";

    public string ExternalSyncStep { get; set; } = string.Empty;

    public string? ExternalSyncError { get; set; }

    public int ExternalSyncAttemptCount { get; set; }

    public DateTime? ExternalSyncLastAttemptAt { get; set; }

    public DateTime? WarehouseAssignedAt { get; set; }

    public string? ExternalAssignPayloadJson { get; set; }

    public int? CreatedReturnById { get; set; }

    public string CreatedReturnByAuthUserKey { get; set; } = string.Empty;

    public string CreatedReturnByName { get; set; } = string.Empty;

    public DateTime CreatedReturnAt { get; set; } = DateTime.UtcNow;

    public int? ConfirmReturnById { get; set; }

    public string ConfirmReturnByAuthUserKey { get; set; } = string.Empty;

    public string ConfirmReturnByName { get; set; } = string.Empty;

    public DateTime? ConfirmReturnAt { get; set; }

    public int? IntransitReturnById { get; set; }

    public string IntransitReturnByAuthUserKey { get; set; } = string.Empty;

    public string IntransitReturnByName { get; set; } = string.Empty;

    public DateTime? IntransitReturnAt { get; set; }

    public DateTime? TakeoutReturnAt { get; set; }

    public DateTime? ArriveReturnAt { get; set; }

    public int? ReceiveReturnById { get; set; }

    public string ReceiveReturnByAuthUserKey { get; set; } = string.Empty;

    public string ReceiveReturnByName { get; set; } = string.Empty;

    public DateTime? ReceiveReturnAt { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public List<ReturnOrderLot> Lots { get; set; } = new();
}
