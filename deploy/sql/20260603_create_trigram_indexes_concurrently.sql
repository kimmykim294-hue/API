-- Production-safe trigram indexes for broad search queries.
-- Run this file with psql outside application startup and outside an explicit transaction.
-- Example:
--   psql "<connection-string>" -f deploy/sql/20260603_create_trigram_indexes_concurrently.sql

CREATE EXTENSION IF NOT EXISTS pg_trgm;

CREATE INDEX CONCURRENTLY IF NOT EXISTS "IX_OrderSummarySnapshots_SearchText_trgm"
    ON "OrderSummarySnapshots" USING gin ("SearchText" gin_trgm_ops);

CREATE INDEX CONCURRENTLY IF NOT EXISTS "IX_OrderSubOrders_SubOrderNo_trgm"
    ON "OrderSubOrders" USING gin ("SubOrderNo" gin_trgm_ops);

CREATE INDEX CONCURRENTLY IF NOT EXISTS "IX_OrderSubOrders_SourceLocation_trgm"
    ON "OrderSubOrders" USING gin ("SourceLocation" gin_trgm_ops);

CREATE INDEX CONCURRENTLY IF NOT EXISTS "IX_OrderSubItems_MaterialNo_trgm"
    ON "OrderSubItems" USING gin ("MaterialNo" gin_trgm_ops);

CREATE INDEX CONCURRENTLY IF NOT EXISTS "IX_OrderSubItems_MaterialDes_trgm"
    ON "OrderSubItems" USING gin ("MaterialDes" gin_trgm_ops);

CREATE INDEX CONCURRENTLY IF NOT EXISTS "IX_OrderNotifications_OrderNo_trgm"
    ON "OrderNotifications" USING gin ("OrderNo" gin_trgm_ops);

CREATE INDEX CONCURRENTLY IF NOT EXISTS "IX_OrderNotifications_ShipmentId_trgm"
    ON "OrderNotifications" USING gin ("ShipmentId" gin_trgm_ops);

CREATE INDEX CONCURRENTLY IF NOT EXISTS "IX_OrderNotifications_MaterialDes_trgm"
    ON "OrderNotifications" USING gin ("MaterialDes" gin_trgm_ops);

CREATE INDEX CONCURRENTLY IF NOT EXISTS "IX_OrderNotifications_Title_trgm"
    ON "OrderNotifications" USING gin ("Title" gin_trgm_ops);

CREATE INDEX CONCURRENTLY IF NOT EXISTS "IX_OrderNotifications_Message_trgm"
    ON "OrderNotifications" USING gin ("Message" gin_trgm_ops);
