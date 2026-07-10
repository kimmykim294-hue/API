using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using OrderApi.Domain;

namespace OrderApi.Models
{
    public class Order
    {
        public int Id { get; set; }

        [Required]
        public string OrderNo { get; set; } = string.Empty;

        public string Line { get; set; } = string.Empty;
        public string WONo { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;

        public string OrderType { get; set; } = OrderApi.Domain.OrderType.Normal;

        public int? IdDropoffStation { get; set; }

        public string DropoffStation { get; set; } = string.Empty;

        public string DropoffStationCode { get; set; } = string.Empty;

        public string Station { get; set; } = string.Empty;

        public DateTime? TimeToUse { get; set; }

        public int? CreatedById { get; set; }

        public string CreatedByAuthUserKey { get; set; } = string.Empty;

        public string CreatedByName { get; set; } = string.Empty;

        public string CurrentStatus { get; set; } = OrderStatusMapper.ToDb(OrderStatus.PENDING);

        public string? TmsOrderNo { get; set; }
        public string TmsDispatchSyncStatus { get; set; } = "Pending";
        public string? TmsDispatchLastError { get; set; }
        public DateTime? TmsDispatchLastSyncAt { get; set; }

        public string WarehouseMaterialRequestSyncStatus { get; set; } = "Pending";
        public int WarehouseMaterialRequestSyncAttemptCount { get; set; }
        public string? WarehouseMaterialRequestSyncLastError { get; set; }
        public DateTime? WarehouseMaterialRequestSyncLastAttemptAt { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public OrderSummarySnapshot? SummarySnapshot { get; set; }
        public OrderTimelineSnapshot? TimelineSnapshot { get; set; }
        public OrderSearchSnapshot? SearchSnapshot { get; set; }

        public List<OrderItem> OrderItems { get; set; } = new();
        public List<OrderSubOrder> SubOrders { get; set; } = new();
        public List<OrderStepLog> OrderStepLogs { get; set; } = new();
    }
}
