using Microsoft.EntityFrameworkCore;

namespace OrderApi.Data;

public static class StartupDatabaseMaintenance
{
    public static async Task RunAsync(AppDbContext db)
    {
        await EnsureOrderTimeToUseColumnsAsync(db);
        await EnsureOrderSubOrderLifecycleColumnsAsync(db);
        await EnsureOrderStepLogSubOrderColumnsAsync(db);
        await EnsureOrderSubOrderActivityColumnsAsync(db);
        await EnsurePrepareLotShipmentIndexesAsync(db);
        await EnsurePrepareLotReceivedByAuthUserKeyColumnAsync(db);
        await EnsureWarehouseMaterialRequestSyncColumnsAsync(db);
        await EnsureOrderIntegrationRequestPhaseColumnsAsync(db);
        await EnsureOrderUpdatedAtColumnAsync(db);
        await EnsureOrderNotificationTransportModeColumnAsync(db);
        await EnsureDashboardEmailSendLogTableAsync(db);
        await db.Database.MigrateAsync();
        await EnsureUserWorkDashboardTablesAsync(db);
        await EnsureReturnNoSequenceAsync(db);
        await EnsureReturnOrderTablesAsync(db);
        await EnsurePermissionScopeRequestTableAsync(db);
        await EnsureScopeRequestNotificationTableAsync(db);
        await NormalizeParentOrderStatusesAsync(db);
    }

    private static async Task EnsureOrderTimeToUseColumnsAsync(AppDbContext db)
    {
        const string sql = """
            ALTER TABLE "Orders" ADD COLUMN IF NOT EXISTS "TimeToUse" timestamp with time zone NULL;
            ALTER TABLE "Orders" ADD COLUMN IF NOT EXISTS "Station" text NOT NULL DEFAULT '';
            ALTER TABLE "OrderItems" ADD COLUMN IF NOT EXISTS "Station" text NOT NULL DEFAULT '';
            ALTER TABLE "OrderSummarySnapshots" ADD COLUMN IF NOT EXISTS "Station" text NOT NULL DEFAULT '';
            ALTER TABLE "OrderSubOrders" ADD COLUMN IF NOT EXISTS "TimeToUse" timestamp with time zone NULL;
            """;

        await db.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task EnsureOrderSubOrderLifecycleColumnsAsync(AppDbContext db)
    {
        const string sql = """
            ALTER TABLE "OrderSubOrders" ADD COLUMN IF NOT EXISTS "ConfirmAt" timestamp with time zone NULL;
            ALTER TABLE "OrderSubOrders" ADD COLUMN IF NOT EXISTS "ConfirmByAuthUserKey" text NOT NULL DEFAULT '';
            ALTER TABLE "OrderSubOrders" ADD COLUMN IF NOT EXISTS "ConfirmById" integer NULL;
            ALTER TABLE "OrderSubOrders" ADD COLUMN IF NOT EXISTS "ConfirmByName" text NOT NULL DEFAULT '';
            ALTER TABLE "OrderSubOrders" ADD COLUMN IF NOT EXISTS "CancelAt" timestamp with time zone NULL;
            ALTER TABLE "OrderSubOrders" ADD COLUMN IF NOT EXISTS "CancelByAuthUserKey" text NOT NULL DEFAULT '';
            ALTER TABLE "OrderSubOrders" ADD COLUMN IF NOT EXISTS "CancelById" integer NULL;
            ALTER TABLE "OrderSubOrders" ADD COLUMN IF NOT EXISTS "CancelByName" text NOT NULL DEFAULT '';
            ALTER TABLE "OrderSubOrders" ADD COLUMN IF NOT EXISTS "CancelReason" text NULL;
            ALTER TABLE "OrderSubOrders" ADD COLUMN IF NOT EXISTS "RejectAt" timestamp with time zone NULL;
            ALTER TABLE "OrderSubOrders" ADD COLUMN IF NOT EXISTS "RejectByAuthUserKey" text NOT NULL DEFAULT '';
            ALTER TABLE "OrderSubOrders" ADD COLUMN IF NOT EXISTS "RejectById" integer NULL;
            ALTER TABLE "OrderSubOrders" ADD COLUMN IF NOT EXISTS "RejectByName" text NOT NULL DEFAULT '';
            ALTER TABLE "OrderSubOrders" ADD COLUMN IF NOT EXISTS "RejectReason" text NULL;
            ALTER TABLE "OrderSubOrders" ADD COLUMN IF NOT EXISTS "TmsOrderNo" text NULL;
            ALTER TABLE "OrderSubOrders" ADD COLUMN IF NOT EXISTS "ArriveAt" timestamp with time zone NULL;
            """;

        await db.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task EnsureWarehouseMaterialRequestSyncColumnsAsync(AppDbContext db)
    {
        const string sql = """
            ALTER TABLE "Orders" ADD COLUMN IF NOT EXISTS "WarehouseMaterialRequestSyncStatus" text NOT NULL DEFAULT 'Pending';
            ALTER TABLE "Orders" ADD COLUMN IF NOT EXISTS "WarehouseMaterialRequestSyncAttemptCount" integer NOT NULL DEFAULT 0;
            ALTER TABLE "Orders" ADD COLUMN IF NOT EXISTS "WarehouseMaterialRequestSyncLastError" text NULL;
            ALTER TABLE "Orders" ADD COLUMN IF NOT EXISTS "WarehouseMaterialRequestSyncLastAttemptAt" timestamp with time zone NULL;
            """;

        await db.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task EnsureOrderSubOrderActivityColumnsAsync(AppDbContext db)
    {
        const string sql = """
            ALTER TABLE "OrderSubOrders" ADD COLUMN IF NOT EXISTS "LastActivityAt" timestamp with time zone NULL;
            UPDATE "OrderSubOrders"
            SET "LastActivityAt" = COALESCE("LastActivityAt", "UpdatedAt", "CreatedAt", NOW())
            WHERE "LastActivityAt" IS NULL;
            UPDATE "OrderSubOrders" so
            SET "ArriveAt" = olog."ArriveAt"
            FROM "OrderStepLogs" olog
            WHERE olog."SubOrderId" = so."Id"
              AND olog."ArriveAt" IS NOT NULL
              AND so."ArriveAt" IS NULL
            ;
            CREATE INDEX IF NOT EXISTS "IX_OrderSubOrders_LastActivityAt" ON "OrderSubOrders" ("LastActivityAt");
            """;

        await db.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task EnsureOrderStepLogSubOrderColumnsAsync(AppDbContext db)
    {
        const string sql = """
            ALTER TABLE "OrderStepLogs" ADD COLUMN IF NOT EXISTS "SubOrderId" integer NULL;
            CREATE INDEX IF NOT EXISTS "IX_OrderStepLogs_SubOrderId" ON "OrderStepLogs" ("SubOrderId");
            UPDATE "OrderStepLogs" osl
            SET "SubOrderId" = so."Id"
            FROM "OrderSubOrders" so
            WHERE osl."SubOrderId" IS NULL
              AND osl."OrderId" = so."OrderId"
              AND osl."StepName" = 'ARRIVED'
              AND osl."ArriveAt" IS NOT NULL
              AND so."ArriveAt" = osl."ArriveAt";
            """;

        await db.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task EnsurePrepareLotShipmentIndexesAsync(AppDbContext db)
    {
        const string sql = """
            CREATE INDEX IF NOT EXISTS "IX_OrderSubItemPrepareLots_ShipmentAt" ON "OrderSubItemPrepareLots" ("ShipmentAt");
            """;

        await db.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task EnsurePrepareLotReceivedByAuthUserKeyColumnAsync(AppDbContext db)
    {
        const string sql = """
            ALTER TABLE "OrderSubItemPrepareLots" ADD COLUMN IF NOT EXISTS "ReceivedByAuthUserKey" text NULL;
            CREATE INDEX IF NOT EXISTS "IX_OrderSubItemPrepareLots_ReceivedByAuthUserKey" ON "OrderSubItemPrepareLots" ("ReceivedByAuthUserKey");
            """;

        await db.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task EnsureOrderIntegrationRequestPhaseColumnsAsync(AppDbContext db)
    {
        const string sql = """
            ALTER TABLE "OrderIntegrationRequests" ADD COLUMN IF NOT EXISTS "WarehouseStatus" text NOT NULL DEFAULT 'PENDING';
            ALTER TABLE "OrderIntegrationRequests" ADD COLUMN IF NOT EXISTS "WarehouseAttemptCount" integer NOT NULL DEFAULT 0;
            ALTER TABLE "OrderIntegrationRequests" ADD COLUMN IF NOT EXISTS "WarehouseLastErrorMessage" text NULL;
            ALTER TABLE "OrderIntegrationRequests" ADD COLUMN IF NOT EXISTS "WarehouseLockedAt" timestamp with time zone NULL;
            ALTER TABLE "OrderIntegrationRequests" ADD COLUMN IF NOT EXISTS "WarehouseCompletedAt" timestamp with time zone NULL;
            ALTER TABLE "OrderIntegrationRequests" ADD COLUMN IF NOT EXISTS "TmsStatus" text NOT NULL DEFAULT 'PENDING';
            ALTER TABLE "OrderIntegrationRequests" ADD COLUMN IF NOT EXISTS "TmsAttemptCount" integer NOT NULL DEFAULT 0;
            ALTER TABLE "OrderIntegrationRequests" ADD COLUMN IF NOT EXISTS "TmsLastErrorMessage" text NULL;
            ALTER TABLE "OrderIntegrationRequests" ADD COLUMN IF NOT EXISTS "TmsLockedAt" timestamp with time zone NULL;
            ALTER TABLE "OrderIntegrationRequests" ADD COLUMN IF NOT EXISTS "TmsCompletedAt" timestamp with time zone NULL;
            """;

        await db.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task EnsureOrderUpdatedAtColumnAsync(AppDbContext db)
    {
        const string sql = """
            ALTER TABLE "Orders" ADD COLUMN IF NOT EXISTS "UpdatedAt" timestamp with time zone NOT NULL DEFAULT NOW();
            UPDATE "Orders"
            SET "UpdatedAt" = COALESCE("UpdatedAt", "CreatedAt", NOW())
            WHERE "UpdatedAt" IS NULL;
            CREATE INDEX IF NOT EXISTS "IX_Orders_UpdatedAt" ON "Orders" ("UpdatedAt");
            """;

        await db.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task EnsureOrderNotificationTransportModeColumnAsync(AppDbContext db)
    {
        const string sql = """
            ALTER TABLE "OrderNotifications" ADD COLUMN IF NOT EXISTS "TransportMode" text NOT NULL DEFAULT '';
            UPDATE "OrderNotifications"
            SET "TransportMode" = COALESCE("TransportMode", '')
            WHERE "TransportMode" IS NULL;
            CREATE INDEX IF NOT EXISTS "IX_OrderNotifications_TransportMode" ON "OrderNotifications" ("TransportMode");
            """;

        await db.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task EnsureDashboardEmailSendLogTableAsync(AppDbContext db)
    {
        const string sql = """
            CREATE TABLE IF NOT EXISTS "DashboardEmailSendLogs" (
                "Id" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                "ScheduleDate" date NOT NULL,
                "ReportDate" date NOT NULL,
                "Subject" text NOT NULL,
                "ToEmails" text NOT NULL,
                "CcEmails" text NULL,
                "SentAtUtc" timestamp with time zone NOT NULL,
                "CreatedAtUtc" timestamp with time zone NOT NULL
            );

            CREATE UNIQUE INDEX IF NOT EXISTS "IX_DashboardEmailSendLogs_ScheduleDate"
                ON "DashboardEmailSendLogs" ("ScheduleDate");

            CREATE INDEX IF NOT EXISTS "IX_DashboardEmailSendLogs_ReportDate"
                ON "DashboardEmailSendLogs" ("ReportDate");

            CREATE INDEX IF NOT EXISTS "IX_DashboardEmailSendLogs_SentAtUtc"
                ON "DashboardEmailSendLogs" ("SentAtUtc");
            """;

        await db.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task EnsureUserWorkDashboardTablesAsync(AppDbContext db)
    {
        const string sql = """
            CREATE TABLE IF NOT EXISTS "OrderWorkSegments" (
                "Id" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                "SegmentDate" date NOT NULL,
                "RoleGroup" text NOT NULL,
                "MetricType" text NOT NULL,
                "OrderId" integer NOT NULL,
                "SubOrderId" integer NULL,
                "ShipmentId" text NULL,
                "UserAuthUserKey" text NOT NULL,
                "UserDisplayName" text NOT NULL,
                "RoleName" text NOT NULL,
                "DepartmentName" text NOT NULL,
                "StartedAt" timestamp with time zone NOT NULL,
                "FinishedAt" timestamp with time zone NULL,
                "DueAt" timestamp with time zone NULL,
                "Status" text NOT NULL,
                "DurationSeconds" integer NULL,
                "UpdatedAt" timestamp with time zone NOT NULL
            );

            CREATE INDEX IF NOT EXISTS "IX_OrderWorkSegments_SegmentDate"
                ON "OrderWorkSegments" ("SegmentDate");

            CREATE INDEX IF NOT EXISTS "IX_OrderWorkSegments_SegmentDate_RoleGroup_MetricType"
                ON "OrderWorkSegments" ("SegmentDate", "RoleGroup", "MetricType");

            CREATE INDEX IF NOT EXISTS "IX_OrderWorkSegments_UserAuthUserKey_SegmentDate"
                ON "OrderWorkSegments" ("UserAuthUserKey", "SegmentDate");

            CREATE INDEX IF NOT EXISTS "IX_OrderWorkSegments_OrderId_SubOrderId_MetricType"
                ON "OrderWorkSegments" ("OrderId", "SubOrderId", "MetricType");

            CREATE INDEX IF NOT EXISTS "IX_OrderWorkSegments_UpdatedAt"
                ON "OrderWorkSegments" ("UpdatedAt");

            CREATE TABLE IF NOT EXISTS "UserWorkDailySummaries" (
                "Id" bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                "SummaryDate" date NOT NULL,
                "RoleGroup" text NOT NULL,
                "MetricType" text NOT NULL,
                "UserAuthUserKey" text NOT NULL,
                "UserDisplayName" text NOT NULL,
                "RoleName" text NOT NULL,
                "DepartmentName" text NOT NULL,
                "TotalCount" integer NOT NULL,
                "OnTimeCount" integer NOT NULL,
                "LateCount" integer NOT NULL,
                "PendingCount" integer NOT NULL,
                "AvgDurationSeconds" integer NULL,
                "UpdatedAt" timestamp with time zone NOT NULL
            );

            CREATE INDEX IF NOT EXISTS "IX_UserWorkDailySummaries_SummaryDate"
                ON "UserWorkDailySummaries" ("SummaryDate");

            CREATE INDEX IF NOT EXISTS "IX_UserWorkDailySummaries_SummaryDate_RoleGroup_MetricType"
                ON "UserWorkDailySummaries" ("SummaryDate", "RoleGroup", "MetricType");

            CREATE INDEX IF NOT EXISTS "IX_UserWorkDailySummaries_UserAuthUserKey_SummaryDate"
                ON "UserWorkDailySummaries" ("UserAuthUserKey", "SummaryDate");

            CREATE INDEX IF NOT EXISTS "IX_UserWorkDailySummaries_UpdatedAt"
                ON "UserWorkDailySummaries" ("UpdatedAt");
            """;

        await db.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task EnsureReturnNoSequenceAsync(AppDbContext db)
    {
        const string sql = """
            CREATE SEQUENCE IF NOT EXISTS "ReturnNoSequence";

            DO $$
            BEGIN
                PERFORM setval('"ReturnNoSequence"', 1, false);
            END $$;
            """;

        await db.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task EnsureReturnOrderTablesAsync(AppDbContext db)
    {
        const string sql = """
            CREATE TABLE IF NOT EXISTS "ReturnOrders" (
                "Id" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                "ReturnNo" text NOT NULL,
                "PickupReturn" text NOT NULL,
                "DropoffReturnId" integer NOT NULL DEFAULT 0,
                "DropoffReturn" text NOT NULL,
                "TimeToUseReturn" timestamp with time zone NULL,
                "ReasonReturn" text NULL,
                "CurrentStatus" text NOT NULL,
                "ExternalSyncStatus" text NOT NULL DEFAULT 'PENDING',
                "ExternalSyncStep" text NOT NULL DEFAULT '',
                "ExternalSyncError" text NULL,
                "ExternalSyncAttemptCount" integer NOT NULL DEFAULT 0,
                "ExternalSyncLastAttemptAt" timestamp with time zone NULL,
                "WarehouseAssignedAt" timestamp with time zone NULL,
                "ExternalAssignPayloadJson" text NULL,
                "CreatedReturnById" integer NULL,
                "CreatedReturnByAuthUserKey" text NOT NULL,
                "CreatedReturnByName" text NOT NULL,
                "CreatedReturnAt" timestamp with time zone NOT NULL,
                "ConfirmReturnById" integer NULL,
                "ConfirmReturnByAuthUserKey" text NOT NULL,
                "ConfirmReturnByName" text NOT NULL,
                "ConfirmReturnAt" timestamp with time zone NULL,
                "IntransitReturnById" integer NULL,
                "IntransitReturnByAuthUserKey" text NOT NULL,
                "IntransitReturnByName" text NOT NULL,
                "IntransitReturnAt" timestamp with time zone NULL,
                "TakeoutReturnAt" timestamp with time zone NULL,
                "ArriveReturnAt" timestamp with time zone NULL,
                "ReceiveReturnById" integer NULL,
                "ReceiveReturnByAuthUserKey" text NOT NULL,
                "ReceiveReturnByName" text NOT NULL,
                "ReceiveReturnAt" timestamp with time zone NULL,
                "UpdatedAt" timestamp with time zone NOT NULL
            );

            ALTER TABLE "ReturnOrders"
                ADD COLUMN IF NOT EXISTS "DropoffReturnId" integer NOT NULL DEFAULT 0;

            ALTER TABLE "ReturnOrders"
                ADD COLUMN IF NOT EXISTS "ExternalSyncStatus" text NOT NULL DEFAULT 'PENDING';

            ALTER TABLE "ReturnOrders"
                ADD COLUMN IF NOT EXISTS "ExternalSyncStep" text NOT NULL DEFAULT '';

            ALTER TABLE "ReturnOrders"
                ADD COLUMN IF NOT EXISTS "ExternalSyncError" text NULL;

            ALTER TABLE "ReturnOrders"
                ADD COLUMN IF NOT EXISTS "ExternalSyncAttemptCount" integer NOT NULL DEFAULT 0;

            ALTER TABLE "ReturnOrders"
                ADD COLUMN IF NOT EXISTS "ExternalSyncLastAttemptAt" timestamp with time zone NULL;

            ALTER TABLE "ReturnOrders"
                ADD COLUMN IF NOT EXISTS "WarehouseAssignedAt" timestamp with time zone NULL;

            ALTER TABLE "ReturnOrders"
                ADD COLUMN IF NOT EXISTS "ExternalAssignPayloadJson" text NULL;

            CREATE UNIQUE INDEX IF NOT EXISTS "IX_ReturnOrders_ReturnNo"
                ON "ReturnOrders" ("ReturnNo");

            CREATE INDEX IF NOT EXISTS "IX_ReturnOrders_CurrentStatus"
                ON "ReturnOrders" ("CurrentStatus");

            CREATE INDEX IF NOT EXISTS "IX_ReturnOrders_ExternalSyncStatus"
                ON "ReturnOrders" ("ExternalSyncStatus");

            CREATE INDEX IF NOT EXISTS "IX_ReturnOrders_ExternalSyncStep"
                ON "ReturnOrders" ("ExternalSyncStep");

            CREATE INDEX IF NOT EXISTS "IX_ReturnOrders_PickupReturn"
                ON "ReturnOrders" ("PickupReturn");

            CREATE INDEX IF NOT EXISTS "IX_ReturnOrders_DropoffReturn"
                ON "ReturnOrders" ("DropoffReturn");

            CREATE INDEX IF NOT EXISTS "IX_ReturnOrders_DropoffReturnId"
                ON "ReturnOrders" ("DropoffReturnId");

            CREATE INDEX IF NOT EXISTS "IX_ReturnOrders_TimeToUseReturn"
                ON "ReturnOrders" ("TimeToUseReturn");

            CREATE INDEX IF NOT EXISTS "IX_ReturnOrders_CreatedReturnAt"
                ON "ReturnOrders" ("CreatedReturnAt");

            CREATE INDEX IF NOT EXISTS "IX_ReturnOrders_CreatedReturnByAuthUserKey"
                ON "ReturnOrders" ("CreatedReturnByAuthUserKey");

            CREATE TABLE IF NOT EXISTS "ReturnOrderLots" (
                "Id" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                "ReturnOrderId" integer NOT NULL,
                "OriginalPrepareLotId" integer NOT NULL,
                "LotNo" text NOT NULL,
                "CreatedAt" timestamp with time zone NOT NULL,
                CONSTRAINT "FK_ReturnOrderLots_ReturnOrders_ReturnOrderId"
                    FOREIGN KEY ("ReturnOrderId") REFERENCES "ReturnOrders" ("Id") ON DELETE CASCADE,
                CONSTRAINT "FK_ReturnOrderLots_OrderSubItemPrepareLots_OriginalPrepareLotId"
                    FOREIGN KEY ("OriginalPrepareLotId") REFERENCES "OrderSubItemPrepareLots" ("Id") ON DELETE RESTRICT
            );

            CREATE INDEX IF NOT EXISTS "IX_ReturnOrderLots_LotNo"
                ON "ReturnOrderLots" ("LotNo");

            CREATE INDEX IF NOT EXISTS "IX_ReturnOrderLots_OriginalPrepareLotId"
                ON "ReturnOrderLots" ("OriginalPrepareLotId");

            CREATE INDEX IF NOT EXISTS "IX_ReturnOrderLots_ReturnOrderId"
                ON "ReturnOrderLots" ("ReturnOrderId");

            CREATE UNIQUE INDEX IF NOT EXISTS "IX_ReturnOrderLots_ReturnOrderId_OriginalPrepareLotId"
                ON "ReturnOrderLots" ("ReturnOrderId", "OriginalPrepareLotId");
            """;

        await db.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task EnsurePermissionScopeRequestTableAsync(AppDbContext db)
    {
        const string sql = """
            CREATE TABLE IF NOT EXISTS "PermissionScopeRequests" (
                "Id" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                "RequestedByAuthUserKey" text NOT NULL,
                "RequestedByDisplayName" text NOT NULL,
                "RequestedByRoleName" text NOT NULL,
                "RequestedLinesJson" text NOT NULL,
                "Reason" text NULL,
                "Status" text NOT NULL,
                "ReviewedByAuthUserKey" text NULL,
                "ReviewedByDisplayName" text NULL,
                "ReviewedByRoleName" text NULL,
                "ReviewNote" text NULL,
                "ReviewedAt" timestamp with time zone NULL,
                "CreatedAt" timestamp with time zone NOT NULL,
                "UpdatedAt" timestamp with time zone NULL
            );

            CREATE INDEX IF NOT EXISTS "IX_PermissionScopeRequests_RequestedByAuthUserKey"
                ON "PermissionScopeRequests" ("RequestedByAuthUserKey");

            CREATE INDEX IF NOT EXISTS "IX_PermissionScopeRequests_Status"
                ON "PermissionScopeRequests" ("Status");

            CREATE INDEX IF NOT EXISTS "IX_PermissionScopeRequests_CreatedAt"
                ON "PermissionScopeRequests" ("CreatedAt");
            """;

        await db.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task EnsureScopeRequestNotificationTableAsync(AppDbContext db)
    {
        const string sql = """
            CREATE TABLE IF NOT EXISTS "ScopeRequestNotifications" (
                "Id" integer GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
                "Type" text NOT NULL,
                "RecipientAuthUserKey" text NOT NULL,
                "RecipientUserId" integer NULL,
                "RecipientDisplayName" text NOT NULL,
                "ScopeRequestId" integer NULL,
                "Title" text NOT NULL,
                "Message" text NOT NULL,
                "ActionUrl" text NULL,
                "DedupeKey" text NOT NULL,
                "IsRead" boolean NOT NULL,
                "ReadAt" timestamp with time zone NULL,
                "CreatedAt" timestamp with time zone NOT NULL
            );

            CREATE INDEX IF NOT EXISTS "IX_ScopeRequestNotifications_RecipientAuthUserKey"
                ON "ScopeRequestNotifications" ("RecipientAuthUserKey");

            CREATE INDEX IF NOT EXISTS "IX_ScopeRequestNotifications_Type"
                ON "ScopeRequestNotifications" ("Type");

            CREATE INDEX IF NOT EXISTS "IX_ScopeRequestNotifications_IsRead"
                ON "ScopeRequestNotifications" ("IsRead");

            CREATE INDEX IF NOT EXISTS "IX_ScopeRequestNotifications_CreatedAt"
                ON "ScopeRequestNotifications" ("CreatedAt");
            """;

        await db.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task NormalizeParentOrderStatusesAsync(AppDbContext db)
    {
        const string normalizeOrdersSql = """
            UPDATE "Orders" o
            SET "CurrentStatus" = CASE
                WHEN NOT EXISTS (
                    SELECT 1
                    FROM "OrderSubOrders" s
                    WHERE s."OrderId" = o."Id"
                )
                THEN CASE
                    WHEN o."CurrentStatus" = 'ORDER_PLACED' THEN 'PENDING'
                    ELSE o."CurrentStatus"
                END
                WHEN NOT EXISTS (
                    SELECT 1
                    FROM "OrderSubOrders" s
                    WHERE s."OrderId" = o."Id"
                      AND s."CurrentStatus" <> 'CANCEL'
                )
                THEN 'CANCEL'
                WHEN NOT EXISTS (
                    SELECT 1
                    FROM "OrderSubOrders" s
                    WHERE s."OrderId" = o."Id"
                      AND s."CurrentStatus" <> 'COMPLETE'
                )
                THEN 'COMPLETE'
                WHEN NOT EXISTS (
                    SELECT 1
                    FROM "OrderSubOrders" s
                    WHERE s."OrderId" = o."Id"
                      AND s."CurrentStatus" <> 'REJECT'
                )
                THEN 'REJECT'
                WHEN EXISTS (
                    SELECT 1
                    FROM "OrderSubOrders" s
                    WHERE s."OrderId" = o."Id"
                      AND s."CurrentStatus" IN ('COMPLETE', 'SHIPMENT_PARTIAL')
                )
                THEN 'SHIPMENT_PARTIAL'
                WHEN EXISTS (
                    SELECT 1
                    FROM "OrderSubOrders" s
                    WHERE s."OrderId" = o."Id"
                      AND s."CurrentStatus" = 'SHIPMENT'
                )
                THEN 'SHIPMENT'
                ELSE 'PENDING'
            END;
            """;

        const string normalizeSummarySnapshotsSql = """
            UPDATE "OrderSummarySnapshots" s
            SET "CurrentStatus" = o."CurrentStatus",
                "UpdatedAt" = NOW()
            FROM "Orders" o
            WHERE s."OrderId" = o."Id"
              AND s."CurrentStatus" <> o."CurrentStatus";
            """;

        await db.Database.ExecuteSqlRawAsync(normalizeOrdersSql);
        await db.Database.ExecuteSqlRawAsync(normalizeSummarySnapshotsSql);
    }
}
