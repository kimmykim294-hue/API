using System.Text.Json.Serialization;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using OrderApi.Domain;

namespace OrderApi.Models
{
    public class OrderItem
    {
        public int Id { get; set; }

        [Required]
        public int OrderId { get; set; }

        [ForeignKey(nameof(OrderId))]
        [JsonIgnore]
        public Order? Order { get; set; }

        public int WorkOrderMaterialSnapshotId { get; set; }

        public string MaterialNo { get; set; } = string.Empty;

        public string MaterialDes { get; set; } = string.Empty;

        public string Unit { get; set; } = string.Empty;

        public string? LoadType { get; set; }

        public string? LocationType { get; set; }

        [NotMapped]
        public string? PickupLocation
        {
            get => SubItems
                .Select(x => x.PickupLocation)
                .FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));
            set { }
        }

        public int? IdDropoffStation { get; set; }

        public string DropoffStation { get; set; } = string.Empty;

        public string DropoffStationCode { get; set; } = string.Empty;

        public string Station { get; set; } = string.Empty;

        public int? MaterialRequestId { get; set; }

        public decimal QtyRequest { get; set; }

        [NotMapped]
        public decimal QtyPrepare
        {
            get => SubItems.Sum(x => x.QtyPrepare);
            set { }
        }

        [NotMapped]
        public decimal BoxQty
        {
            get => SubItems.Sum(x => x.BoxQty);
            set { }
        }

        [NotMapped]
        public decimal QtyReceive
        {
            get => SubItems.Sum(x => x.QtyReceive);
            set { }
        }

        [NotMapped]
        public string PrepareReason
        {
            get => string.Join("; ", SubItems
                .Select(x => x.PrepareReason)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase));
            set { }
        }

        public DateTime? LastSyncAt { get; set; }

        public string ReservedLotsJson { get; set; } = string.Empty;

        [JsonIgnore]
        public List<OrderSubItem> SubItems { get; set; } = new();
    }
}
