using Microsoft.EntityFrameworkCore;
using OrderApi.Models;

namespace OrderApi.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<Order> Orders => Set<Order>();

    public DbSet<OrderSummarySnapshot> OrderSummarySnapshots => Set<OrderSummarySnapshot>();

    public DbSet<OrderTimelineSnapshot> OrderTimelineSnapshots => Set<OrderTimelineSnapshot>();

    public DbSet<OrderSearchSnapshot> OrderSearchSnapshots => Set<OrderSearchSnapshot>();

    public DbSet<OrderReadModelRefreshQueue> OrderReadModelRefreshQueues => Set<OrderReadModelRefreshQueue>();

    public DbSet<OrderDailyOverviewSummary> OrderDailyOverviewSummaries => Set<OrderDailyOverviewSummary>();

    public DbSet<OrderDailyOverviewRefreshQueue> OrderDailyOverviewRefreshQueues => Set<OrderDailyOverviewRefreshQueue>();

    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    public DbSet<OrderSubOrder> OrderSubOrders => Set<OrderSubOrder>();

    public DbSet<OrderSubItem> OrderSubItems => Set<OrderSubItem>();

    public DbSet<OrderSubItemPrepareLot> OrderSubItemPrepareLots => Set<OrderSubItemPrepareLot>();

    public DbSet<ReturnOrder> ReturnOrders => Set<ReturnOrder>();

    public DbSet<ReturnOrderLot> ReturnOrderLots => Set<ReturnOrderLot>();

    public DbSet<OrderStepLog> OrderStepLogs => Set<OrderStepLog>();

    public DbSet<OrderIntegrationRequest> OrderIntegrationRequests => Set<OrderIntegrationRequest>();

    public DbSet<OrderNotification> OrderNotifications => Set<OrderNotification>();

    public DbSet<OrderCreateIdempotency> OrderCreateIdempotencies => Set<OrderCreateIdempotency>();

    public DbSet<AppUser> AppUsers => Set<AppUser>();

      public DbSet<ProductionPlanImport> ProductionPlanImports => Set<ProductionPlanImport>();
  
      public DbSet<ProductionPlanItem> ProductionPlanItems => Set<ProductionPlanItem>();

      public DbSet<ProductionPlanImportRevision> ProductionPlanImportRevisions => Set<ProductionPlanImportRevision>();

    public DbSet<AppDepartment> AppDepartments => Set<AppDepartment>();

    public DbSet<AppLine> AppLines => Set<AppLine>();

    public DbSet<UserLineAccess> UserLineAccesses => Set<UserLineAccess>();

    public DbSet<PermissionScopeRequest> PermissionScopeRequests => Set<PermissionScopeRequest>();

    public DbSet<ScopeRequestNotification> ScopeRequestNotifications => Set<ScopeRequestNotification>();

    public DbSet<UserActivityState> UserActivityStates => Set<UserActivityState>();

    public DbSet<PickupLocationMapping> PickupLocationMappings => Set<PickupLocationMapping>();

    public DbSet<DashboardEmailSendLog> DashboardEmailSendLogs => Set<DashboardEmailSendLog>();

    public DbSet<OrderWorkSegment> OrderWorkSegments => Set<OrderWorkSegment>();

    public DbSet<UserWorkDailySummary> UserWorkDailySummaries => Set<UserWorkDailySummary>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasSequence<long>("OrderNoSequence");
        modelBuilder.HasSequence<long>("ReturnNoSequence");

        modelBuilder.Entity<Order>()
            .HasOne(x => x.SummarySnapshot)
            .WithOne(x => x.Order)
            .HasForeignKey<OrderSummarySnapshot>(x => x.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Order>()
            .HasOne(x => x.TimelineSnapshot)
            .WithOne(x => x.Order)
            .HasForeignKey<OrderTimelineSnapshot>(x => x.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Order>()
            .HasOne(x => x.SearchSnapshot)
            .WithOne(x => x.Order)
            .HasForeignKey<OrderSearchSnapshot>(x => x.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<OrderReadModelRefreshQueue>()
            .HasOne(x => x.Order)
            .WithOne()
            .HasForeignKey<OrderReadModelRefreshQueue>(x => x.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Order>()
            .HasIndex(x => x.OrderNo)
            .IsUnique();

        modelBuilder.Entity<Order>()
            .HasIndex(x => x.CurrentStatus);

        modelBuilder.Entity<Order>()
            .HasIndex(x => x.TmsOrderNo);

        modelBuilder.Entity<Order>()
            .HasIndex(x => x.TmsDispatchSyncStatus);

        modelBuilder.Entity<Order>()
            .HasIndex(x => x.TmsDispatchLastSyncAt);

        modelBuilder.Entity<Order>()
            .HasIndex(x => x.CreatedAt);

        modelBuilder.Entity<Order>()
            .HasIndex(x => x.UpdatedAt);

        modelBuilder.Entity<Order>()
            .HasIndex(x => x.DropoffStation);

        modelBuilder.Entity<Order>()
            .HasIndex(x => x.TimeToUse);

        modelBuilder.Entity<Order>()
            .HasIndex(x => x.CreatedByName);

        modelBuilder.Entity<Order>()
            .HasIndex(x => x.CreatedByAuthUserKey);

        modelBuilder.Entity<Order>()
            .HasIndex(x => x.Line);

        modelBuilder.Entity<Order>()
            .HasIndex(x => x.WONo);

        modelBuilder.Entity<Order>()
            .HasIndex(x => x.Model);

        modelBuilder.Entity<OrderTimelineSnapshot>()
            .HasIndex(x => x.PreparingAt);

        modelBuilder.Entity<OrderSummarySnapshot>()
            .HasIndex(x => x.OrderNo);

        modelBuilder.Entity<OrderSummarySnapshot>()
            .HasIndex(x => x.WONo);

        modelBuilder.Entity<OrderSummarySnapshot>()
            .HasIndex(x => x.Model);

        modelBuilder.Entity<OrderSummarySnapshot>()
            .HasIndex(x => x.CurrentStatus);

        modelBuilder.Entity<OrderSummarySnapshot>()
            .HasIndex(x => x.CreatedAt);

        modelBuilder.Entity<OrderSummarySnapshot>()
            .HasIndex(x => x.CreatedByAuthUserKey);

        modelBuilder.Entity<OrderSummarySnapshot>()
            .HasIndex(x => new { x.CurrentStatus, x.CreatedAt });

        modelBuilder.Entity<OrderSummarySnapshot>()
            .HasIndex(x => new { x.DropoffStation, x.CreatedAt });

        modelBuilder.Entity<OrderSummarySnapshot>()
            .HasIndex(x => new { x.CreatedByAuthUserKey, x.CreatedAt });

        modelBuilder.Entity<OrderSummarySnapshot>()
            .HasIndex(x => x.Line);

        modelBuilder.Entity<OrderSummarySnapshot>()
            .HasIndex(x => x.DropoffStation);

        modelBuilder.Entity<OrderSummarySnapshot>()
            .HasIndex(x => x.TmsDispatchRef);

        modelBuilder.Entity<OrderSummarySnapshot>()
            .HasIndex(x => x.TimeToUse);

        modelBuilder.Entity<OrderSummarySnapshot>()
            .HasIndex(x => x.CompleteAt);

        modelBuilder.Entity<OrderSummarySnapshot>()
            .HasIndex(x => x.UpdatedAt);

        modelBuilder.Entity<OrderTimelineSnapshot>()
            .HasIndex(x => x.CancelAt);

        modelBuilder.Entity<OrderTimelineSnapshot>()
            .HasIndex(x => x.CompleteAt);

        modelBuilder.Entity<OrderTimelineSnapshot>()
            .HasIndex(x => x.UpdatedAt);

        modelBuilder.Entity<OrderSearchSnapshot>()
            .HasIndex(x => x.UpdatedAt);

        modelBuilder.Entity<OrderReadModelRefreshQueue>()
            .HasIndex(x => x.EnqueuedAt);

        modelBuilder.Entity<OrderReadModelRefreshQueue>()
            .HasIndex(x => x.UpdatedAt);

        modelBuilder.Entity<OrderDailyOverviewSummary>()
            .HasIndex(x => x.UpdatedAt);

        modelBuilder.Entity<OrderDailyOverviewRefreshQueue>()
            .HasIndex(x => x.EnqueuedAt);

        modelBuilder.Entity<OrderDailyOverviewRefreshQueue>()
            .HasIndex(x => x.UpdatedAt);

        modelBuilder.Entity<OrderWorkSegment>()
            .HasIndex(x => x.SegmentDate);

        modelBuilder.Entity<OrderWorkSegment>()
            .HasIndex(x => new { x.SegmentDate, x.RoleGroup, x.MetricType });

        modelBuilder.Entity<OrderWorkSegment>()
            .HasIndex(x => new { x.UserAuthUserKey, x.SegmentDate });

        modelBuilder.Entity<OrderWorkSegment>()
            .HasIndex(x => new { x.OrderId, x.SubOrderId, x.MetricType });

        modelBuilder.Entity<OrderWorkSegment>()
            .HasIndex(x => x.UpdatedAt);

        modelBuilder.Entity<OrderWorkSegment>()
            .ToTable("OrderWorkSegments");

        modelBuilder.Entity<UserWorkDailySummary>()
            .HasIndex(x => x.SummaryDate);

        modelBuilder.Entity<UserWorkDailySummary>()
            .HasIndex(x => new { x.SummaryDate, x.RoleGroup, x.MetricType });

        modelBuilder.Entity<UserWorkDailySummary>()
            .HasIndex(x => new { x.UserAuthUserKey, x.SummaryDate });

        modelBuilder.Entity<UserWorkDailySummary>()
            .HasIndex(x => x.UpdatedAt);

        modelBuilder.Entity<UserWorkDailySummary>()
            .ToTable("UserWorkDailySummaries");

        modelBuilder.Entity<OrderItem>()
            .HasIndex(x => x.OrderId);

        modelBuilder.Entity<OrderSubOrder>()
            .HasOne(x => x.Order)
            .WithMany(x => x.SubOrders)
            .HasForeignKey(x => x.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<OrderSubOrder>()
            .HasIndex(x => x.OrderId);

        modelBuilder.Entity<OrderSubOrder>()
            .HasIndex(x => x.SubOrderNo)
            .IsUnique();

        modelBuilder.Entity<OrderSubOrder>()
            .HasIndex(x => x.SourceLocation);

        modelBuilder.Entity<OrderSubOrder>()
            .HasIndex(x => x.LocationType);

        modelBuilder.Entity<OrderSubOrder>()
            .HasIndex(x => x.CurrentStatus);

        modelBuilder.Entity<OrderSubOrder>()
            .HasIndex(x => x.LastActivityAt);

        modelBuilder.Entity<OrderSubOrder>()
            .HasIndex(x => x.CreatedAt);

        modelBuilder.Entity<OrderSubOrder>()
            .HasIndex(x => new { x.CurrentStatus, x.CreatedAt });

        modelBuilder.Entity<OrderSubOrder>()
            .HasIndex(x => new { x.LocationType, x.CreatedAt });

        modelBuilder.Entity<OrderSubItem>()
            .HasOne(x => x.OrderSubOrder)
            .WithMany(x => x.SubItems)
            .HasForeignKey(x => x.OrderSubOrderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<OrderSubItem>()
            .HasOne(x => x.OrderItem)
            .WithMany(x => x.SubItems)
            .HasForeignKey(x => x.OrderItemId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<OrderSubItem>()
            .HasIndex(x => x.OrderSubOrderId);

        modelBuilder.Entity<OrderSubItem>()
            .HasIndex(x => x.OrderItemId);

        modelBuilder.Entity<OrderSubItem>()
            .HasIndex(x => x.MaterialNo);

        modelBuilder.Entity<OrderSubItem>()
            .HasIndex(x => x.LotNo);

        modelBuilder.Entity<OrderSubItem>()
            .HasIndex(x => x.SourceLocation);

        modelBuilder.Entity<OrderSubItemPrepareLot>()
            .HasOne(x => x.OrderSubItem)
            .WithMany(x => x.PrepareLots)
            .HasForeignKey(x => x.OrderSubItemId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<OrderSubItemPrepareLot>()
            .HasIndex(x => x.OrderSubItemId);

        modelBuilder.Entity<OrderSubItemPrepareLot>()
            .HasIndex(x => x.LotNo);

        modelBuilder.Entity<OrderSubItemPrepareLot>()
            .HasIndex(x => x.PartNo);

        modelBuilder.Entity<OrderSubItemPrepareLot>()
            .HasIndex(x => x.Status);

        modelBuilder.Entity<OrderSubItemPrepareLot>()
            .HasIndex(x => x.ShipmentId);

        modelBuilder.Entity<OrderSubItemPrepareLot>()
            .HasIndex(x => x.ShipmentAt);

        modelBuilder.Entity<OrderSubItemPrepareLot>()
            .HasIndex(x => x.CreatedAt);

        modelBuilder.Entity<OrderSubItemPrepareLot>()
            .HasIndex(x => new { x.CreatedAt, x.ShipmentId });

        modelBuilder.Entity<ReturnOrder>()
            .HasMany(x => x.Lots)
            .WithOne(x => x.ReturnOrder)
            .HasForeignKey(x => x.ReturnOrderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<ReturnOrder>()
            .HasIndex(x => x.ReturnNo)
            .IsUnique();

        modelBuilder.Entity<ReturnOrder>()
            .HasIndex(x => x.CurrentStatus);

        modelBuilder.Entity<ReturnOrder>()
            .HasIndex(x => x.ExternalSyncStatus);

        modelBuilder.Entity<ReturnOrder>()
            .HasIndex(x => x.ExternalSyncStep);

        modelBuilder.Entity<ReturnOrder>()
            .HasIndex(x => x.PickupReturn);

        modelBuilder.Entity<ReturnOrder>()
            .HasIndex(x => x.DropoffReturn);

        modelBuilder.Entity<ReturnOrder>()
            .HasIndex(x => x.DropoffReturnId);

        modelBuilder.Entity<ReturnOrder>()
            .HasIndex(x => x.TimeToUseReturn);

        modelBuilder.Entity<ReturnOrder>()
            .HasIndex(x => x.CreatedReturnAt);

        modelBuilder.Entity<ReturnOrder>()
            .HasIndex(x => x.CreatedReturnByAuthUserKey);

        modelBuilder.Entity<ReturnOrderLot>()
            .HasOne(x => x.OriginalPrepareLot)
            .WithMany()
            .HasForeignKey(x => x.OriginalPrepareLotId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<ReturnOrderLot>()
            .HasIndex(x => x.ReturnOrderId);

        modelBuilder.Entity<ReturnOrderLot>()
            .HasIndex(x => x.OriginalPrepareLotId);

        modelBuilder.Entity<ReturnOrderLot>()
            .HasIndex(x => x.LotNo);

        modelBuilder.Entity<ReturnOrderLot>()
            .HasIndex(x => new { x.ReturnOrderId, x.OriginalPrepareLotId })
            .IsUnique();

        modelBuilder.Entity<OrderStepLog>()
            .HasOne(x => x.Order)
            .WithMany(x => x.OrderStepLogs)
            .HasForeignKey(x => x.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<OrderStepLog>()
            .HasOne(x => x.SubOrder)
            .WithMany(x => x.OrderStepLogs)
            .HasForeignKey(x => x.SubOrderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<OrderStepLog>()
            .HasIndex(x => x.OrderId);

        modelBuilder.Entity<OrderStepLog>()
            .HasIndex(x => x.SubOrderId);

        modelBuilder.Entity<OrderStepLog>()
            .HasIndex(x => x.StepName);

        modelBuilder.Entity<OrderStepLog>()
            .HasIndex(x => x.StepAt);

        modelBuilder.Entity<OrderStepLog>()
            .HasIndex(x => new { x.OrderId, x.StepName, x.StepAt });

        modelBuilder.Entity<OrderStepLog>()
            .HasIndex(x => new { x.OrderId, x.SubOrderId, x.StepName, x.StepAt });

        modelBuilder.Entity<OrderStepLog>()
            .HasIndex(x => x.ActionByAuthUserKey);

        modelBuilder.Entity<OrderStepLog>()
            .HasIndex(x => new { x.ActionByAuthUserKey, x.StepAt });

        modelBuilder.Entity<OrderStepLog>()
            .HasIndex(x => new { x.StepAt, x.ActionByAuthUserKey });

        modelBuilder.Entity<OrderStepLog>()
            .HasIndex(x => x.ActionByName);

        modelBuilder.Entity<OrderStepLog>()
            .HasIndex(x => new { x.StepAt, x.ActionByName });

        modelBuilder.Entity<OrderStepLog>()
            .HasIndex(x => x.ActionByRoleName);

        modelBuilder.Entity<OrderStepLog>()
            .HasIndex(x => x.ActionByDepartmentName);

        modelBuilder.Entity<OrderStepLog>()
            .HasIndex(x => x.DeliveryType);

        modelBuilder.Entity<OrderStepLog>()
            .HasIndex(x => x.PickupLocation);

        modelBuilder.Entity<OrderStepLog>()
            .HasIndex(x => x.DropoffLocation);

        modelBuilder.Entity<OrderIntegrationRequest>()
            .HasOne(x => x.Order)
            .WithMany()
            .HasForeignKey(x => x.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<OrderIntegrationRequest>()
            .HasOne(x => x.SubOrder)
            .WithMany()
            .HasForeignKey(x => x.SubOrderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<OrderIntegrationRequest>()
            .HasIndex(x => new { x.OrderId, x.SubOrderId, x.RequestType })
            .IsUnique();

        modelBuilder.Entity<OrderIntegrationRequest>()
            .HasIndex(x => x.Status);

        modelBuilder.Entity<OrderIntegrationRequest>()
            .HasIndex(x => x.SubOrderId);

        modelBuilder.Entity<OrderIntegrationRequest>()
            .HasIndex(x => x.CreatedAt);

        modelBuilder.Entity<OrderIntegrationRequest>()
            .HasIndex(x => x.LockedAt);

        modelBuilder.Entity<OrderNotification>()
            .HasOne(x => x.Order)
            .WithMany()
            .HasForeignKey(x => x.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<OrderNotification>()
            .Property(x => x.DeliveryBy)
            .HasDefaultValue(string.Empty);

        modelBuilder.Entity<OrderNotification>()
            .Property(x => x.ShipmentId)
            .HasDefaultValue(string.Empty);

        modelBuilder.Entity<OrderNotification>()
            .Property(x => x.MaterialNo)
            .HasDefaultValue(string.Empty);

        modelBuilder.Entity<OrderNotification>()
            .Property(x => x.MaterialDes)
            .HasDefaultValue(string.Empty);

        modelBuilder.Entity<OrderNotification>()
            .HasIndex(x => new { x.RecipientAuthUserKey, x.DedupeKey })
            .IsUnique();

        modelBuilder.Entity<OrderNotification>()
            .HasIndex(x => new { x.RecipientAuthUserKey, x.IsRead, x.CreatedAt });

        modelBuilder.Entity<OrderNotification>()
            .HasIndex(x => new { x.RecipientAuthUserKey, x.ShipmentId, x.LotNo, x.IsRead });

        modelBuilder.Entity<OrderNotification>()
            .HasIndex(x => x.OrderId);

        modelBuilder.Entity<OrderCreateIdempotency>()
            .HasIndex(x => new { x.RequesterKey, x.IdempotencyKey })
            .IsUnique();

        modelBuilder.Entity<OrderCreateIdempotency>()
            .HasIndex(x => x.Status);

        modelBuilder.Entity<OrderCreateIdempotency>()
            .HasIndex(x => x.OrderId);

        modelBuilder.Entity<OrderCreateIdempotency>()
            .HasIndex(x => x.UpdatedAt);

        modelBuilder.Entity<ProductionPlanImport>()
            .HasIndex(x => x.FileName);

        modelBuilder.Entity<ProductionPlanImport>()
            .HasIndex(x => x.UploadedAt);

        modelBuilder.Entity<ProductionPlanImport>()
            .ToTable("ProductionPlanImports");

        modelBuilder.Entity<ProductionPlanImport>()
            .HasMany(x => x.Revisions)
            .WithOne(x => x.Import)
            .HasForeignKey(x => x.ProductionPlanImportId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<ProductionPlanItem>()
            .HasOne(x => x.Import)
            .WithMany(x => x.Items)
            .HasForeignKey(x => x.ProductionPlanImportId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<ProductionPlanItem>()
            .HasIndex(x => x.ProductionPlanImportId);

        modelBuilder.Entity<ProductionPlanItem>()
            .HasIndex(x => x.Model);

        modelBuilder.Entity<ProductionPlanItem>()
            .HasIndex(x => x.WoNo);

        modelBuilder.Entity<ProductionPlanItem>()
            .HasIndex(x => x.StartDate);

        modelBuilder.Entity<ProductionPlanItem>()
            .HasIndex(x => x.PriorityRank);

        modelBuilder.Entity<ProductionPlanItem>()
            .ToTable("ProductionPlanItems");

        modelBuilder.Entity<ProductionPlanImportRevision>()
            .HasIndex(x => x.ProductionPlanImportId);

        modelBuilder.Entity<ProductionPlanImportRevision>()
            .HasIndex(x => new { x.ProductionPlanImportId, x.RevisionNo })
            .IsUnique();

        modelBuilder.Entity<ProductionPlanImportRevision>()
            .HasIndex(x => x.IsCurrent);

        modelBuilder.Entity<ProductionPlanImportRevision>()
            .HasIndex(x => x.UpdatedAt);

        modelBuilder.Entity<ProductionPlanImportRevision>()
            .ToTable("ProductionPlanImportRevisions");

        modelBuilder.Entity<AppUser>()
            .HasIndex(x => x.AuthUserKey)
            .IsUnique();

        modelBuilder.Entity<AppUser>()
            .HasIndex(x => x.RoleName);

        modelBuilder.Entity<AppUser>()
            .HasIndex(x => x.DepartmentId);

        modelBuilder.Entity<AppUser>()
            .HasIndex(x => x.IsActive);

        modelBuilder.Entity<AppUser>()
            .HasOne(x => x.Department)
            .WithMany(x => x.Users)
            .HasForeignKey(x => x.DepartmentId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<AppUser>()
            .ToTable("AppUsers");

        modelBuilder.Entity<AppDepartment>()
            .HasIndex(x => x.DepartmentName)
            .IsUnique();

        modelBuilder.Entity<AppDepartment>()
            .ToTable("AppDepartments");

        modelBuilder.Entity<AppLine>()
            .HasIndex(x => x.LineName)
            .IsUnique();

        modelBuilder.Entity<AppLine>()
            .ToTable("AppLines");

        modelBuilder.Entity<UserLineAccess>()
            .HasIndex(x => x.AppUserId);

        modelBuilder.Entity<UserLineAccess>()
            .HasIndex(x => x.AppLineId);

        modelBuilder.Entity<UserLineAccess>()
            .HasIndex(x => new { x.AppUserId, x.AppLineId })
            .IsUnique();

        modelBuilder.Entity<UserLineAccess>()
            .HasOne(x => x.AppUser)
            .WithMany(x => x.LineAccesses)
            .HasForeignKey(x => x.AppUserId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<UserLineAccess>()
            .HasOne(x => x.AppLine)
            .WithMany(x => x.UserAccesses)
            .HasForeignKey(x => x.AppLineId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<UserLineAccess>()
            .ToTable("UserLineAccesses");

        modelBuilder.Entity<PermissionScopeRequest>()
            .HasIndex(x => x.RequestedByAuthUserKey);

        modelBuilder.Entity<PermissionScopeRequest>()
            .HasIndex(x => x.Status);

        modelBuilder.Entity<PermissionScopeRequest>()
            .HasIndex(x => x.CreatedAt);

        modelBuilder.Entity<PermissionScopeRequest>()
            .ToTable("PermissionScopeRequests");

        modelBuilder.Entity<ScopeRequestNotification>()
            .HasIndex(x => x.RecipientAuthUserKey);

        modelBuilder.Entity<ScopeRequestNotification>()
            .HasIndex(x => x.Type);

        modelBuilder.Entity<ScopeRequestNotification>()
            .HasIndex(x => x.IsRead);

        modelBuilder.Entity<ScopeRequestNotification>()
            .HasIndex(x => x.CreatedAt);

        modelBuilder.Entity<ScopeRequestNotification>()
            .ToTable("ScopeRequestNotifications");

        modelBuilder.Entity<UserActivityState>()
            .HasIndex(x => x.AuthUserKey)
            .IsUnique();

        modelBuilder.Entity<UserActivityState>()
            .HasIndex(x => x.TokenId);

        modelBuilder.Entity<UserActivityState>()
            .HasIndex(x => x.LastActivityAt);

        modelBuilder.Entity<UserActivityState>()
            .HasIndex(x => x.UpdatedAt);

        modelBuilder.Entity<PickupLocationMapping>()
            .HasIndex(x => x.WarehouseLocationCode)
            .IsUnique();

        modelBuilder.Entity<PickupLocationMapping>()
            .HasIndex(x => x.CreatedAt);

        modelBuilder.Entity<PickupLocationMapping>()
            .HasIndex(x => x.UpdatedAt);

        modelBuilder.Entity<UserActivityState>()
            .ToTable("UserActivityStates");

        modelBuilder.Entity<PickupLocationMapping>()
            .ToTable("PickupLocationMappings");

        modelBuilder.Entity<DashboardEmailSendLog>()
            .HasIndex(x => x.ScheduleDate)
            .IsUnique();

        modelBuilder.Entity<DashboardEmailSendLog>()
            .HasIndex(x => x.ReportDate);

        modelBuilder.Entity<DashboardEmailSendLog>()
            .HasIndex(x => x.SentAtUtc);

        modelBuilder.Entity<DashboardEmailSendLog>()
            .ToTable("DashboardEmailSendLogs");
    }
}
