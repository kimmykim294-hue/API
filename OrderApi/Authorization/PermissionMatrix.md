# Permission Matrix

`OrderApi` no longer owns role-to-permission grants. The central auth service owns:

- Role and department in one role name, such as `Operator_WIP` or `Supervisor_Production`
- Permission claims in the JWT, using the keys from `PermissionCatalog`

`OrderApi` still owns line scope and business filters. A permission says what the user may do; line/location filters decide which data rows the user may touch.

## Permission Keys

Orders:

- `orders.view_all`
- `orders.view_created_by_current_user`
- `orders.view_by_responsible_lines`
- `orders.view_by_location_type.busrun`
- `orders.view_by_location_type.warehouse`
- `orders.view_by_location_type.smt`
- `orders.view_by_location_type.ptm`
- `orders.create`
- `orders.create.location_types.wip`
- `orders.create.location_types.busrun`
- `orders.create.location_types.warehouse`
- `orders.create.location_types.smt`
- `orders.create.location_types.ptm`
- `orders.create.future_3_days`
- `orders.confirm`
- `orders.confirm.location_types.wip`
- `orders.confirm.location_types.busrun`
- `orders.confirm.location_types.warehouse`
- `orders.confirm.location_types.smt`
- `orders.confirm.location_types.ptm`
- `orders.submit.location_types.wip`
- `orders.submit.location_types.busrun`
- `orders.submit.location_types.warehouse`
- `orders.submit.location_types.smt`
- `orders.submit.location_types.ptm`

Shipments:

- `shipments.receive_own`
- `shipments.receive_by_responsible_lines`
- `shipments.receive_by_location_types_without_responsible_lines`

Notifications:

- `notifications.view_lot_arrived_own`
- `notifications.view_lot_arrived_by_responsible_lines`
- `notifications.view_lot_arrived_by_location_types_without_responsible_lines`

Production plans:

- `production_plans.view`
- `production_plans.update`

Dashboard:

- `dashboard.view_activity`
- `dashboard.view_orders_overview`
- `dashboard.view_orders_cancel`
- `dashboard.view_orders_shipment`
- `dashboard.view_orders_line`
- `dashboard.view_orders_line_daily`
- `dashboard.view_orders_users`

Administration:

- `work_orders.manage_line`
- `permissions.manage`

## Role Matrix

`Admin`

- All permissions

`Supervisor_Production`

- `orders.view_created_by_current_user`
- `orders.view_by_responsible_lines`
- `orders.create`
- `orders.create.location_types.busrun`
- `orders.create.location_types.warehouse`
- `orders.create.location_types.smt`
- `orders.create.location_types.ptm`
- `orders.create.future_3_days`
- `orders.cancel`
- `shipments.receive_own`
- `shipments.receive_by_responsible_lines`
- `notifications.view_lot_arrived_by_responsible_lines`
- `production_plans.view`
- All dashboard permissions

`Operator_Production`

- `orders.view_created_by_current_user`
- `orders.create`
- `orders.create.location_types.wip`
- `shipments.receive_own`
- `notifications.view_lot_arrived_own`
- `production_plans.view`
- All dashboard permissions

`Supervisor_WIP`

- `orders.view_created_by_current_user`
- `orders.create`
- `orders.create.location_types.busrun`
- `orders.create.location_types.warehouse`
- `orders.create.location_types.smt`
- `orders.create.location_types.ptm`
- `orders.cancel`
- `production_plans.view`
- All dashboard permissions

`Operator_WIP`

- `orders.view_by_responsible_lines`
- `orders.confirm.location_types.wip`
- `orders.submit.location_types.wip`
- `shipments.receive_by_location_types_without_responsible_lines`
- `notifications.view_lot_arrived_by_location_types_without_responsible_lines`
- `production_plans.view`
- All dashboard permissions

`Supervisor_Busrun`, `Supervisor_Warehouse`, `Supervisor_SMT`, `Supervisor_PTM`

- `orders.view_created_by_current_user`
- `orders.cancel`
- `production_plans.view`
- All dashboard permissions

`Operator_Busrun`

- `orders.view_by_location_type.busrun`
- `orders.confirm.location_types.busrun`
- `orders.submit.location_types.busrun`
- `production_plans.view`
- All dashboard permissions

`Operator_Warehouse`

- `orders.view_by_location_type.warehouse`
- `orders.confirm.location_types.warehouse`
- `orders.submit.location_types.warehouse`
- `production_plans.view`
- All dashboard permissions

`Operator_SMT`

- `orders.view_by_location_type.smt`
- `orders.confirm.location_types.smt`
- `orders.submit.location_types.smt`
- `production_plans.view`
- All dashboard permissions

`Operator_PTM`

- `orders.view_by_location_type.ptm`
- `orders.confirm.location_types.ptm`
- `orders.submit.location_types.ptm`
- `production_plans.view`
- All dashboard permissions

`Engineer_IE`, `Engineer_AE`, `Engineer_ME`

- `orders.view_all`
- `production_plans.view`
- `production_plans.update`
- All dashboard permissions
