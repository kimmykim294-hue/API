namespace OrderApi.Authorization;

public static class PermissionCatalog
{
    public const string OrdersViewAll = "orders.view_all";
    public const string OrdersViewCreatedByCurrentUser = "orders.view_created_by_current_user";
    public const string OrdersViewByResponsibleLines = "orders.view_by_responsible_lines";
    public const string OrdersViewByLocationBusrun = "orders.view_by_location_type.busrun";
    public const string OrdersViewByLocationWarehouse = "orders.view_by_location_type.warehouse";
    public const string OrdersViewByLocationSmt = "orders.view_by_location_type.smt";
    public const string OrdersViewByLocationPtm = "orders.view_by_location_type.ptm";
    public const string OrdersCreate = "orders.create";
    public const string OrdersCreateLocationWip = "orders.create.location_types.wip";
    public const string OrdersCreateLocationWarehouse = "orders.create.location_types.warehouse";
    public const string OrdersCreateLocationBusrun = "orders.create.location_types.busrun";
    public const string OrdersCreateLocationSmt = "orders.create.location_types.smt";
    public const string OrdersCreateLocationPtm = "orders.create.location_types.ptm";
    public const string OrdersCreateFuture3Days = "orders.create.future_3_days";
    public const string OrdersConfirm = "orders.confirm";
    public const string OrdersConfirmLocationWip = "orders.confirm.location_types.wip";
    public const string OrdersConfirmLocationBusrun = "orders.confirm.location_types.busrun";
    public const string OrdersConfirmLocationWarehouse = "orders.confirm.location_types.warehouse";
    public const string OrdersConfirmLocationSmt = "orders.confirm.location_types.smt";
    public const string OrdersConfirmLocationPtm = "orders.confirm.location_types.ptm";
    public const string OrdersSubmitLocationWip = "orders.submit.location_types.wip";
    public const string OrdersSubmitLocationBusrun = "orders.submit.location_types.busrun";
    public const string OrdersSubmitLocationWarehouse = "orders.submit.location_types.warehouse";
    public const string OrdersSubmitLocationSmt = "orders.submit.location_types.smt";
    public const string OrdersSubmitLocationPtm = "orders.submit.location_types.ptm";
    public const string OrdersCancel = "orders.cancel";
    public const string WorkOrdersManageLine = "work_orders.manage_line";
    public const string ShipmentsReceiveOwn = "shipments.receive_own";
    public const string ShipmentsReceiveByResponsibleLines = "shipments.receive_by_responsible_lines";
    public const string ShipmentsReceiveByLocationTypesWithoutResponsibleLines = "shipments.receive_by_location_types_without_responsible_lines";
    public const string NotificationsViewLotArrivedOwn = "notifications.view_lot_arrived_own";
    public const string NotificationsViewLotArrivedByResponsibleLines = "notifications.view_lot_arrived_by_responsible_lines";
    public const string NotificationsViewLotArrivedByLocationTypesWithoutResponsibleLines = "notifications.view_lot_arrived_by_location_types_without_responsible_lines";
    public const string ProductionPlansView = "production_plans.view";
    public const string ProductionPlansUpdate = "production_plans.update";
    public const string DashboardViewActivity = "dashboard.view_activity";
    public const string DashboardViewOrdersOverview = "dashboard.view_orders_overview";
    public const string DashboardViewOrdersCancel = "dashboard.view_orders_cancel";
    public const string DashboardViewOrdersShipment = "dashboard.view_orders_shipment";
    public const string DashboardViewOrdersLine = "dashboard.view_orders_line";
    public const string DashboardViewOrdersLineDaily = "dashboard.view_orders_line_daily";
    public const string DashboardViewOrdersUsers = "dashboard.view_orders_users";
    public const string PermissionsManage = "permissions.manage";

    public static readonly IReadOnlyList<PermissionDefinition> Definitions =
    [
        new(OrdersViewAll, "View all orders", "Orders", "Can see every order without line or creator restrictions."),
        new(OrdersViewCreatedByCurrentUser, "View own orders only", "Orders", "Restrict order visibility to orders created by the current user."),
        new(OrdersViewByResponsibleLines, "View responsible lines", "Orders", "Can view orders based on assigned line scope."),
        new(OrdersViewByLocationBusrun, "View Busrun orders", "Orders", "Can view Busrun orders."),
        new(OrdersViewByLocationWarehouse, "View Warehouse orders", "Orders", "Can view Warehouse orders."),
        new(OrdersViewByLocationSmt, "View SMT orders", "Orders", "Can view SMT orders."),
        new(OrdersViewByLocationPtm, "View PTM orders", "Orders", "Can view PTM orders."),
        new(OrdersCreate, "Create orders", "Orders", "Can create new orders."),
        new(OrdersCreateLocationWip, "Create orders in WIP", "Orders", "Can create orders with WIP location type."),
        new(OrdersCreateLocationWarehouse, "Create orders in Warehouse", "Orders", "Can create orders with Warehouse location type."),
        new(OrdersCreateLocationBusrun, "Create orders in Busrun", "Orders", "Can create orders with Busrun location type."),
        new(OrdersCreateLocationSmt, "Create orders in SMT", "Orders", "Can create orders with SMT location type."),
        new(OrdersCreateLocationPtm, "Create orders in PTM", "Orders", "Can create orders with PTM location type."),
        new(OrdersCreateFuture3Days, "Create orders within 3 calendar days", "Orders", "Can create orders whose TimeToUse date is today, tomorrow, or the day after tomorrow."),
        new(OrdersConfirm, "Confirm orders", "Orders", "Can move orders from PENDING to ORDER_PLACED."),
        new(OrdersConfirmLocationWip, "Confirm WIP sub orders", "Orders", "Can confirm sub orders with WIP location type."),
        new(OrdersConfirmLocationBusrun, "Confirm Busrun sub orders", "Orders", "Can confirm sub orders with Busrun location type."),
        new(OrdersConfirmLocationWarehouse, "Confirm Warehouse sub orders", "Orders", "Can confirm sub orders with Warehouse location type."),
        new(OrdersConfirmLocationSmt, "Confirm SMT sub orders", "Orders", "Can confirm sub orders with SMT location type."),
        new(OrdersConfirmLocationPtm, "Confirm PTM sub orders", "Orders", "Can confirm sub orders with PTM location type."),
        new(OrdersSubmitLocationWip, "Submit WIP sub orders", "Orders", "Can submit prepared lots for WIP sub orders."),
        new(OrdersSubmitLocationBusrun, "Submit Busrun sub orders", "Orders", "Can submit prepared lots for Busrun sub orders."),
        new(OrdersSubmitLocationWarehouse, "Submit Warehouse sub orders", "Orders", "Can submit prepared lots for Warehouse sub orders."),
        new(OrdersSubmitLocationSmt, "Submit SMT sub orders", "Orders", "Can submit prepared lots for SMT sub orders."),
        new(OrdersSubmitLocationPtm, "Submit PTM sub orders", "Orders", "Can submit prepared lots for PTM sub orders."),
        new(OrdersCancel, "Cancel orders", "Orders", "Can cancel orders or sub orders."),
        new(WorkOrdersManageLine, "Manage work order lines", "Work Orders", "Can manage work orders for assigned lines."),
        new(ShipmentsReceiveOwn, "Receive own shipment lots", "Shipments", "Can receive shipment lots for orders created by the current user."),
        new(ShipmentsReceiveByResponsibleLines, "Receive responsible line shipment lots", "Shipments", "Can receive shipment lots for orders whose dropoff line is assigned to the current user."),
        new(ShipmentsReceiveByLocationTypesWithoutResponsibleLines, "Receive unassigned location type shipment lots", "Shipments", "Can receive shipment lots by location type when no responsible line is assigned."),
        new(NotificationsViewLotArrivedOwn, "View own lot arrived notifications", "Notifications", "Can receive lot-arrived notifications for own orders."),
        new(NotificationsViewLotArrivedByResponsibleLines, "View responsible line lot arrived notifications", "Notifications", "Can receive lot-arrived notifications for assigned lines."),
        new(NotificationsViewLotArrivedByLocationTypesWithoutResponsibleLines, "View unassigned location type lot arrived notifications", "Notifications", "Can receive lot-arrived notifications by location type when no responsible line is assigned."),
        new(ProductionPlansView, "View production plans", "Production Plans", "Can view production plans and revisions."),
        new(ProductionPlansUpdate, "Update production plans", "Production Plans", "Can import, save, and update production plans."),
        new(DashboardViewActivity, "View activity dashboard", "Dashboard", "Can see today's activity dashboard."),
        new(DashboardViewOrdersOverview, "View order overview dashboard", "Dashboard", "Can see order overview dashboards."),
        new(DashboardViewOrdersCancel, "View order cancel dashboard", "Dashboard", "Can see order cancel dashboards."),
        new(DashboardViewOrdersShipment, "View order shipment dashboard", "Dashboard", "Can see order shipment dashboards."),
        new(DashboardViewOrdersLine, "View line dashboard", "Dashboard", "Can see line dashboards."),
        new(DashboardViewOrdersLineDaily, "View line daily dashboard", "Dashboard", "Can see line daily dashboards."),
        new(DashboardViewOrdersUsers, "View user dashboard", "Dashboard", "Can see user dashboards."),
        new(PermissionsManage, "Manage permission scope data", "Administration", "Can edit permission profiles, lines, and scope requests.")
    ];
}

public sealed record PermissionDefinition(
    string Key,
    string DisplayName,
    string Category,
    string Description);
