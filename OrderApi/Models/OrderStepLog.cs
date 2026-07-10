using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace OrderApi.Models
{
    public class OrderStepLog
    {
        public int Id { get; set; }

        [Required]
        public int OrderId { get; set; }

        [ForeignKey(nameof(OrderId))]
        [JsonIgnore]
        public Order? Order { get; set; }

        public int? SubOrderId { get; set; }

        [ForeignKey(nameof(SubOrderId))]
        [JsonIgnore]
        public OrderSubOrder? SubOrder { get; set; }

        [Required]
        public string StepName { get; set; } = string.Empty;

        public string ActionStatus { get; set; } = string.Empty;

        public DateTime? StepAt { get; set; }

        public int? ActionByUserId { get; set; }

        public string ActionByAuthUserKey { get; set; } = string.Empty;

        public string ActionByName { get; set; } = string.Empty;

        public string ActionByRoleName { get; set; } = string.Empty;

        public string ActionByDepartmentName { get; set; } = string.Empty;

        public string DeliveryType { get; set; } = string.Empty;

        public string PickupLocation { get; set; } = string.Empty;

        public string DropoffLocation { get; set; } = string.Empty;

        public DateTime? ArriveAt { get; set; }

        public string CancelReason { get; set; } = string.Empty;

        public string RejectReason { get; set; } = string.Empty;

        public string PartialReason { get; set; } = string.Empty;

    }
}
