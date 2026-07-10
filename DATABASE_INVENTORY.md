# Database Inventory

This file is a working map of the OMS database tables. Its goal is to make the
schema easier to reason about before we remove or redesign anything.

## Status Guide

| Status | Meaning |
| --- | --- |
| Keep | Active table used by the current application flow. |
| Cache | Read model or summary table used to keep dashboards/lists fast. |
| Review | Still referenced by code, but may be simplified in a future cleanup. |
| Drop Candidate | Potentially removable only after a usage audit, migration plan, and deployment check. |

## Table Groups

### Core Order

These tables represent the actual order workflow. Do not remove these unless the
business flow itself changes.

| Table | Purpose | Status | Notes |
| --- | --- | --- | --- |
| `Orders` | Main order header. | Keep | Source of the order lifecycle. |
| `OrderItems` | Items/materials under an order. | Keep | Used by order creation, warehouse, shipment, and dashboard logic. |
| `OrderSubOrders` | Work/shipment units derived from order items. | Keep | Important for WIP, warehouse, busrun/SMT/PTM/manual delivery flow. |
| `OrderSubItems` | Item details under sub-orders. | Keep | Supports prepare/shipment detail. |
| `OrderSubItemPrepareLots` | Lot-level prepare details. | Keep | Keep while prepare lot tracking exists. |
| `OrderStepLogs` | Audit trail of order/sub-order actions. | Keep | Important for "who did what", dashboards, and troubleshooting. |
| `OrderNotifications` | Order notification records. | Keep | Used by notification endpoints. |
| `OrderIntegrationRequests` | External integration request tracking. | Keep | Used for retry/audit of external syncs. |
| `OrderCreateIdempotencies` | Duplicate create protection. | Keep | Prevents repeated order creation from duplicate requests. |

### Return Order

| Table | Purpose | Status | Notes |
| --- | --- | --- | --- |
| `ReturnOrders` | Return order header. | Keep | Active return feature. |
| `ReturnOrderLots` | Lot details for returns. | Keep | Active return feature. |

### Production Plan

| Table | Purpose | Status | Notes |
| --- | --- | --- | --- |
| `ProductionPlanImports` | Production plan import batch/header. | Keep | Used by production plan endpoints. |
| `ProductionPlanItems` | Imported production plan rows. | Keep | Used by plan lookup and priority views. |
| `ProductionPlanImportRevisions` | Revision history for imported plans. | Keep | Useful for audit/history. |

### Dashboard And Read Models

These tables intentionally duplicate or pre-compute data so high-volume screens
do not need to recalculate everything from raw order tables every time.

| Table | Purpose | Status | Notes |
| --- | --- | --- | --- |
| `OrderSummarySnapshots` | Order list/summary read model. | Cache | Keep for fast order listing/search. |
| `OrderTimelineSnapshots` | Timeline read model. | Cache | Keep for fast timeline display. |
| `OrderSearchSnapshots` | Search-focused read model. | Cache | Keep for fast search/filter. |
| `OrderDailyOverviewSummaries` | Daily dashboard overview summary. | Cache | Counts overview metrics by day, including cancel by `CancelAt`. |
| `OrderWorkSegments` | Per-action user work segments. | Cache | New user-work dashboard base table. |
| `UserWorkDailySummaries` | Daily per-user/per-role metric summary. | Cache | New user-work dashboard aggregate table. |
| `DashboardEmailSendLogs` | Dashboard email delivery log. | Keep | Useful for email audit and preventing duplicate sends. |

### Refresh Queues

These tables exist to keep read models eventually consistent without making user
requests recalculate everything synchronously.

| Table | Purpose | Status | Notes |
| --- | --- | --- | --- |
| `OrderReadModelRefreshQueues` | Queue for refreshing order read models. | Keep | Check consumer before any cleanup. |
| `OrderDailyOverviewRefreshQueues` | Queue for refreshing daily overview summaries. | Keep | Check consumer before any cleanup. |

### User, Permission, And Scope

These tables are the most tempting to simplify, but also the riskiest because
they affect permissions and data visibility.

| Table | Purpose | Status | Notes |
| --- | --- | --- | --- |
| `AppUsers` | OMS user profile linked to auth identity. | Keep | Central to permission checks and action attribution. |
| `AppDepartments` | Department master linked from `AppUsers.DepartmentId`. | Review | Still referenced by authorization, dashboard, notification, and order services. Do not drop directly. |
| `AppLines` | Line master used for line-scoped permissions. | Review | Still referenced by permission endpoints and user line scope service. |
| `UserLineAccesses` | User-to-line access mapping. | Review | Still used for line visibility/scope. |
| `PermissionScopeRequests` | Requests for broader permission/scope access. | Review | Keep while scope request feature exists. |
| `ScopeRequestNotifications` | Notifications for permission scope requests. | Review | Keep while scope request feature exists. |
| `UserActivityStates` | Tracks latest activity/read state per user. | Review | Check whether current UI still uses all fields before cleanup. |

### Configuration / Mapping

| Table | Purpose | Status | Notes |
| --- | --- | --- | --- |
| `PickupLocationMappings` | Maps pickup/location inputs to system values. | Keep | Used by pickup-location mapping endpoints and order flow. |

## Current Cleanup Opinion

The schema is not "too many tables" for the current feature set. The confusing
part is that operational tables, permission tables, cache tables, and legacy-ish
support tables are all visible at the same level.

Recommended next step: clean by feature, not by table.

1. Start with one feature area, for example `Department`.
2. List every code path that reads/writes it.
3. Decide the replacement model, such as role-based department inference or a plain `DepartmentName` field.
4. Backfill data and deploy the replacement while keeping the old table.
5. Remove old foreign keys/code references.
6. Drop the table only after the application no longer references it.

## Specific Note: `AppDepartments`

`AppDepartments` looks like a cleanup candidate from the UI perspective, but it
is still active in backend logic. It is used to resolve user department for:

- authorization rules,
- dashboard grouping/filtering,
- notifications,
- order action attribution,
- department-based access checks.

If we want to remove it later, the safer plan is:

1. Add/standardize a denormalized department value on `AppUsers` or infer it from role.
2. Update authorization and dashboard code to stop loading `AppUser.Department`.
3. Backfill existing users.
4. Run both models temporarily.
5. Add a migration to remove `DepartmentId` and `AppDepartments`.

## Specific Note: Dashboard Cache Tables

Tables like `OrderDailyOverviewSummaries`, `OrderWorkSegments`, and
`UserWorkDailySummaries` are intentionally added to avoid slow dashboards when
data grows. They should be documented as cache/read-model tables rather than
treated as duplicate source-of-truth tables.

## Review Checklist Before Dropping Any Table

- Is there a `DbSet` for the table in `pDbContext`?
- Is the model referenced by services, endpoints, authorization, background jobs, or migrations?
- Does the frontend still call an endpoint that depends on it?
- Does a background refresh service or startup maintenance job touch it?
- Is there historical/audit data that needs to be archived?
- Can we deploy the replacement first and drop the table in a later release?

