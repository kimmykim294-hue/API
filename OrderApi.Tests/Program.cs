using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using OrderApi.Authorization;
using OrderApi.Domain;
using OrderApi.Models;
using OrderApi.Services.Common;
using OrderApi.Services.External.Warehouse;

var tests = new List<(string Name, Action Test)>
{
    ("Canonical role checks", TestCanonicalRoleChecks),
    ("OrderPermissionRules department role checks", TestDepartmentRoleChecks),
    ("Permission claim checks", TestPermissionClaimChecks),
    ("WIP supervisor plan-only rule", TestWipSupervisorPlanOnlyRule),
    ("Department-wide operator visibility mapping", TestDepartmentWideOperatorVisibilityMapping),
    ("Department dashboard WIP grouping", TestDepartmentDashboardWipGrouping),
    ("Arrived lots visibility by department", TestArrivedLotsVisibility),
    ("Shipment lot receive rule", TestShipmentLotReceiveRule),
    ("TMS AMR uses station as drop location", TestTmsAmrUsesStationAsDropLocation),
    ("TMS manual and fleet use dropoff code", TestTmsManualAndFleetUseDropoffCode),
    ("TMS payload omits pod flags", TestTmsPayloadOmitsPodFlags),
    ("Location type normalization helpers", TestLocationTypeHelpers),
    ("Warehouse inventory search does not send idempotency key", TestWarehouseInventorySearchDoesNotSendIdempotencyKey)
};

var failures = 0;
foreach (var (name, test) in tests)
{
    try
    {
        test();
        Console.WriteLine($"PASS {name}");
    }
    catch (Exception ex)
    {
        failures++;
        Console.WriteLine($"FAIL {name}");
        Console.WriteLine(ex.Message);
    }
}

Console.WriteLine(failures == 0
    ? $"All {tests.Count} tests passed."
    : $"{failures} test(s) failed.");

return failures == 0 ? 0 : 1;

static void TestCanonicalRoleChecks()
{
    AssertTrue(AccessRoles.IsAdmin("Admin"), "Admin should be recognized as admin.");
    AssertTrue(AccessRoles.IsSupervisor("Supervisor"), "Supervisor should be recognized.");
    AssertTrue(AccessRoles.IsSupervisor("Supervisor_Production"), "Supervisor_Production should be recognized as supervisor.");
    AssertTrue(AccessRoles.IsOperator("Operator"), "Operator should be recognized.");
    AssertTrue(AccessRoles.IsOperator("Operator_Busrun"), "Operator_Busrun should be recognized as operator.");
    AssertTrue(AccessRoles.IsEngineer("Engineer_IE"), "Engineer_IE should be recognized as engineer.");
    AssertTrue(string.Equals(AccessRoles.GetDepartmentFromRole("Operator_WIP"), "WIP", StringComparison.OrdinalIgnoreCase), "Operator_WIP should expose WIP department.");
    AssertTrue(AccessRoles.IsSupervisor("Busrun_Supervisor"), "Busrun_Supervisor should be recognized as supervisor.");
    AssertTrue(AccessRoles.IsSupervisor("OMS_Production_Supervisor"), "OMS_Production_Supervisor should be recognized as supervisor.");
    AssertTrue(string.Equals(AccessRoles.GetDepartmentFromRole("Busrun_Supervisor"), "Busrun", StringComparison.OrdinalIgnoreCase), "Busrun_Supervisor should expose Busrun department.");
    AssertTrue(string.Equals(AccessRoles.NormalizeRoleName("OMS_Production_Supervisor"), "Supervisor_Production", StringComparison.OrdinalIgnoreCase), "OMS_Production_Supervisor should normalize to Supervisor_Production.");
    AssertTrue(string.Equals(AccessRoles.ResolveBestRoleName([ "Supervisor", "WMS_Production_Supervisor", "OMS_Production_Supervisor" ]), "Supervisor_Production", StringComparison.OrdinalIgnoreCase), "OMS app role should win over generic and WMS roles.");
    AssertFalse(AccessRoles.IsAdmin("Supervisor"), "Supervisor is not admin.");
    AssertFalse(AccessRoles.IsOperator("Supervisor"), "Supervisor is not operator.");
}

static void TestDepartmentRoleChecks()
{
    AssertTrue(OrderPermissionRules.IsProductionSupervisor(User("Supervisor", "Production")), "Production Supervisor should match.");
    AssertTrue(OrderPermissionRules.IsProductionSupervisor(User("Supervisor_Production", "")), "Supervisor_Production should match from role suffix.");
    AssertTrue(OrderPermissionRules.IsProductionSupervisor(User("OMS_Production_Supervisor", "")), "OMS_Production_Supervisor should match from central auth role.");
    AssertTrue(OrderPermissionRules.IsWipSupervisor(User("Supervisor", "WIP")), "WIP Supervisor should match.");
    AssertTrue(OrderPermissionRules.IsWipOperator(User("Operator", "WIP")), "WIP Operator should match.");
    AssertTrue(OrderPermissionRules.IsWipOperator(User("Operator_WIP", "")), "Operator_WIP should match from role suffix.");
    AssertTrue(OrderPermissionRules.IsDepartmentWideOrderVisibilityOperator(User("Operator", "Warehouse")), "Warehouse operator should have department-wide visibility.");
    AssertTrue(OrderPermissionRules.IsDepartmentWideOrderVisibilityOperator(User("Operator", "Busrun")), "Busrun operator should have department-wide visibility.");
    AssertTrue(OrderPermissionRules.IsDepartmentWideOrderVisibilityOperator(User("Operator", "SMT")), "SMT operator should have department-wide visibility.");
    AssertTrue(OrderPermissionRules.IsDepartmentWideOrderVisibilityOperator(User("Operator", "PTM")), "PTM operator should have department-wide visibility.");
    AssertFalse(OrderPermissionRules.IsDepartmentWideOrderVisibilityOperator(User("Operator", "WIP")), "WIP operator should not use department-wide visibility mapping.");
    AssertTrue(OrderPermissionRules.IsDepartmentWideOrderVisibilityOperator(User("Supervisor", "Warehouse")), "Warehouse supervisor should use department-wide visibility.");
}

static void TestPermissionClaimChecks()
{
    var user = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("permission", PermissionCatalog.OrdersViewByResponsibleLines),
            new Claim("permissions", $"{PermissionCatalog.OrdersCreate} {PermissionCatalog.OrdersCreateLocationWip}")
        ],
        "Test"));

    AssertTrue(PermissionClaims.HasPermission(user, PermissionCatalog.OrdersViewByResponsibleLines), "Single permission claim should be recognized.");
    AssertTrue(PermissionClaims.HasPermission(user, PermissionCatalog.OrdersCreateLocationWip), "Space-separated permission claim should be recognized.");
    AssertFalse(PermissionClaims.HasPermission(user, PermissionCatalog.OrdersViewAll), "Missing permission should not be granted.");
}

static void TestWipSupervisorPlanOnlyRule()
{
    AssertTrue(OrderPermissionRules.RequiresWipSupervisorPlanOnly(User("Supervisor", "WIP"), OrderType.Normal), "WIP Supervisor should be blocked for NORMAL.");
    AssertFalse(OrderPermissionRules.RequiresWipSupervisorPlanOnly(User("Supervisor", "WIP"), OrderType.Plan), "WIP Supervisor should be allowed for PLAN.");
    AssertFalse(OrderPermissionRules.RequiresWipSupervisorPlanOnly(User("Supervisor", "Production"), OrderType.Normal), "Production Supervisor is not restricted by this rule.");
}

static void TestDepartmentWideOperatorVisibilityMapping()
{
    AssertSequenceEqual(
        [ "WAREHOUSE" ],
        OrderPermissionRules.GetDepartmentWideLocationTypeAliases("Warehouse"),
        "Warehouse should map to WAREHOUSE.");

    AssertSequenceEqual(
        [ "BUSRUN" ],
        OrderPermissionRules.GetDepartmentWideLocationTypeAliases("Busrun"),
        "Busrun should map to BUSRUN.");

    AssertSequenceEqual(
        [ "SMT" ],
        OrderPermissionRules.GetDepartmentWideLocationTypeAliases("SMT"),
        "SMT should map to SMT.");

    AssertSequenceEqual(
        [ "PTM" ],
        OrderPermissionRules.GetDepartmentWideLocationTypeAliases("PTM"),
        "PTM should map to PTM.");

    AssertSequenceEqual(
        Array.Empty<string>(),
        OrderPermissionRules.GetDepartmentWideLocationTypeAliases("WIP"),
        "WIP should not use department-wide alias mapping.");
}

static void TestDepartmentDashboardWipGrouping()
{
    var normalizeDepartmentName = typeof(OrderApi.Services.Implementations.DashboardService)
        .GetMethod("NormalizeDepartmentName", BindingFlags.NonPublic | BindingFlags.Static);

    if (normalizeDepartmentName == null)
    {
        throw new InvalidOperationException("Could not find DashboardService.NormalizeDepartmentName.");
    }

    var wip = (string)normalizeDepartmentName.Invoke(null, [ "WIP" ])!;
    var other = (string)normalizeDepartmentName.Invoke(null, [ "unknown" ])!;

    AssertTrue(string.Equals(wip, "WIP", StringComparison.OrdinalIgnoreCase), "WIP should stay as its own department bucket.");
    AssertTrue(string.Equals(other, "Other", StringComparison.OrdinalIgnoreCase), "Unknown departments should still fall back to Other.");
}

static void TestArrivedLotsVisibility()
{
    var arrivedWipLot = NewLot("ARRIVED", "WIP");
    var arrivedBusrunLot = NewLot("ARRIVED", "SMT");
    var pendingWipLot = NewLot("PENDING", "SMT");

    var wipVisible = OrderPermissionRules.CanViewArrivedNonMatchingSubOrder(User("Operator", "WIP"), NewSubOrder("SMT", arrivedWipLot));
    AssertTrue(wipVisible, $"WIP department should see arrived non-WIP sub order. Actual={wipVisible}.");

    AssertFalse(
        OrderPermissionRules.CanViewArrivedNonMatchingSubOrder(User("Operator", "WIP"), NewSubOrder("WIP", pendingWipLot)),
        "WIP department should not see non-arrived lot.");

    AssertFalse(
        OrderPermissionRules.CanViewArrivedNonMatchingSubOrder(User("Operator", "Busrun"), NewSubOrder("BUSRUN", arrivedBusrunLot)),
        "Busrun department should not get the special arrived visibility for its own BUSRUN sub order.");

    AssertFalse(
        OrderPermissionRules.CanViewArrivedNonMatchingSubOrder(User("Operator", "Busrun"), NewSubOrder("SMT", arrivedBusrunLot)),
        "Busrun department should not get special arrived visibility for non-Busrun sub orders.");
}

static void TestShipmentLotReceiveRule()
{
    var productionSupervisor = User("Supervisor", "Production");
    var accessibleLines = new[] { "F01", "F02" };
    var creator = "creator-001";
    var viewer = "viewer-001";

    var wipLot = NewShipmentLot(
        lotStatus: "PENDING",
        locationType: "WIP",
        createdByAuthUserKey: creator,
        line: "F01");
    var busrunLot = NewShipmentLot(
        lotStatus: "PENDING",
        locationType: "BUSRUN",
        createdByAuthUserKey: creator,
        line: "F01");
    var wipLotOtherLine = NewShipmentLot(
        lotStatus: "PENDING",
        locationType: "WIP",
        createdByAuthUserKey: creator,
        line: "F03");

    AssertTrue(
        OrderPermissionRules.CanReceiveShipmentLot(productionSupervisor, wipLot, creator, accessibleLines),
        "Production supervisor should receive WIP lot on accessible line.");

    var blockedByLine = OrderPermissionRules.CanReceiveShipmentLot(productionSupervisor, wipLotOtherLine, viewer, accessibleLines);
    AssertFalse(blockedByLine, $"Production supervisor should be blocked for inaccessible line. Actual={blockedByLine}.");

    AssertTrue(
        OrderPermissionRules.CanReceiveShipmentLot(User("Operator", "Busrun"), busrunLot, creator, Array.Empty<string>()),
        "Busrun department should receive BUSRUN lots.");

    AssertFalse(
        OrderPermissionRules.CanReceiveShipmentLot(User("Operator", "SMT"), busrunLot, creator, Array.Empty<string>()),
        "Non-Busrun department should not receive BUSRUN lots.");
}

static void TestTmsAmrUsesStationAsDropLocation()
{
    var payload = TmsDispatchPayloadFactory.CreateDeliveryOrder(NewTmsSubOrder("AMR"));

    AssertTrue(payload.Items.Count == 1, "TMS payload should contain one prepared lot.");
    AssertTrue(
        string.Equals(payload.Items[0].DropLocationCode, "STATION-AHF-06", StringComparison.Ordinal),
        $"AMR must send station as drop location. Actual={payload.Items[0].DropLocationCode}.");
}

static void TestTmsManualAndFleetUseDropoffCode()
{
    var manualPayload = TmsDispatchPayloadFactory.CreateDeliveryOrder(NewTmsSubOrder("Manual"));
    var fleetPayload = TmsDispatchPayloadFactory.CreateDeliveryOrder(NewTmsSubOrder("Fleet"));

    AssertTrue(
        string.Equals(manualPayload.Items[0].DropLocationCode, "LOC-000168", StringComparison.Ordinal),
        $"Manual must send dropoff station code. Actual={manualPayload.Items[0].DropLocationCode}.");
    AssertTrue(
        string.Equals(fleetPayload.Items[0].DropLocationCode, "LOC-000168", StringComparison.Ordinal),
        $"Fleet must send dropoff station code. Actual={fleetPayload.Items[0].DropLocationCode}.");
}

static void TestTmsPayloadOmitsPodFlags()
{
    var payload = TmsDispatchPayloadFactory.CreateDeliveryOrder(NewTmsSubOrder("AMR"));
    var json = JsonSerializer.Serialize(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web));

    AssertFalse(json.Contains("requiresDropPod", StringComparison.Ordinal), "TMS payload must not include requiresDropPod.");
    AssertFalse(json.Contains("requiresPickupPod", StringComparison.Ordinal), "TMS payload must not include requiresPickupPod.");
}

static void TestLocationTypeHelpers()
{
    AssertTrue(OrderPermissionRules.IsBusrunDepartment("Busrun"), "Busrun department should match.");
    AssertTrue(OrderPermissionRules.IsBusrunDepartment("BUSRUN"), "Busrun uppercase should match.");
    AssertTrue(OrderPermissionRules.IsBusrunLocationType("BUSRUN"), "BUSRUN should be recognized as busrun location.");
    AssertTrue(OrderPermissionRules.IsWipLocationType("WIP"), "WIP should be recognized as WIP location.");
    AssertTrue(OrderPermissionRules.IsWipLocationType("WORK_IN_PROCESS"), "WORK_IN_PROCESS should be recognized as WIP location.");
    AssertFalse(OrderPermissionRules.IsWipLocationType("SMT"), "SMT should not be WIP location.");
}

static void TestWarehouseInventorySearchDoesNotSendIdempotencyKey()
{
    var handler = new CapturingHttpMessageHandler(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
    {
        Content = new StringContent(
            """
            {
              "page": 1,
              "pageSize": 20,
              "total": 1,
              "totalPages": 1,
              "totalAvailable": 17,
              "data": []
            }
            """,
            System.Text.Encoding.UTF8,
            "application/json")
    });
    var httpClient = new HttpClient(handler)
    {
        BaseAddress = new Uri("http://warehouse.test")
    };

    var client = new WarehouseApiClient(
        httpClient,
        Options.Create(new WarehouseApiOptions()),
        new HttpContextAccessor(),
        NullLogger<WarehouseApiClient>.Instance);

    var result = client.SearchInventoryLotsAsync(new WarehouseInventoryLotsApiRequest
    {
        PartNo = "3462802800",
        WorkOrder = "36225034115",
        LocationType = "Busrun",
        AvailableOnly = true
    }).GetAwaiter().GetResult();

    AssertTrue(result.IsSuccess, "Warehouse inventory search should parse a valid response.");
    AssertFalse(handler.Request?.Headers.Contains("Idempotency-Key") == true, "Inventory search must not send Idempotency-Key.");
}

static AppUser User(string roleName, string departmentName)
{
    return new AppUser
    {
        AuthUserKey = $"{departmentName}-{roleName}".Replace(' ', '_'),
        DisplayName = $"{departmentName} {roleName}",
        RoleName = roleName,
        Department = new AppDepartment { DepartmentName = departmentName }
    };
}

static OrderSubOrder NewTmsSubOrder(string transportMode)
{
    var orderItem = new OrderItem
    {
        Id = 1,
        OrderId = 1,
        MaterialNo = "MAT-1",
        MaterialDes = "Material",
        Unit = "KGM",
        Station = "STATION-AHF-06",
        DropoffStation = "AHF_06",
        DropoffStationCode = "LOC-000168",
        QtyRequest = 1
    };

    var lot = new OrderSubItemPrepareLot
    {
        LotNo = "LOT-1",
        PartNo = "MAT-1",
        Qty = 1,
        PickupLocation = "SHELF1"
    };

    var subItem = new OrderSubItem
    {
        Id = 1,
        OrderItemId = orderItem.Id,
        OrderItem = orderItem,
        MaterialNo = "MAT-1",
        MaterialDes = "Material",
        Unit = "KGM",
        PickupLocation = "SHELF1",
        QtyRequest = 1,
        QtyPrepare = 1,
        PrepareLots = [lot]
    };

    var subOrder = new OrderSubOrder
    {
        Id = 1,
        OrderId = 1,
        SubOrderNo = $"OD-TEST-{transportMode.ToUpperInvariant()}",
        TransportMode = transportMode,
        PreparingByName = "tester",
        SubItems = [subItem]
    };

    var order = new Order
    {
        Id = 1,
        OrderNo = "OD-TEST",
        CreatedByName = "tester",
        Station = "STATION-AHF-06",
        DropoffStation = "AHF_06",
        DropoffStationCode = "LOC-000168",
        OrderItems = [orderItem],
        SubOrders = [subOrder]
    };

    orderItem.Order = order;
    orderItem.SubItems = [subItem];
    subOrder.Order = order;
    subItem.OrderSubOrder = subOrder;
    lot.OrderSubItem = subItem;

    return subOrder;
}

static OrderSubOrder NewSubOrder(string locationType, OrderSubItemPrepareLot lot)
{
    var subItem = new OrderSubItem
    {
        OrderItemId = 1,
        OrderSubOrderId = 1,
        MaterialNo = "MAT-1",
        MaterialDes = "Material",
        Unit = "PCS",
        PrepareLots = [lot]
    };

    var subOrder = new OrderSubOrder
    {
        OrderId = 1,
        SubOrderNo = $"SO-1-{locationType}",
        LocationType = locationType,
        SubItems = [subItem]
    };

    var order = new Order
    {
        OrderNo = "ORD-1",
        Line = "F01",
        CreatedByAuthUserKey = lot.ReceivedByAuthUserKey ?? "creator-001",
        SubOrders = [subOrder]
    };

    subOrder.Order = order;
    subItem.OrderSubOrder = subOrder;
    lot.OrderSubItem = subItem;
    return subOrder;
}

static OrderSubItemPrepareLot NewLot(string status, string locationType)
{
    return new OrderSubItemPrepareLot
    {
        LotNo = "LOT-1",
        PartNo = "PART-1",
        Qty = 1,
        Status = status,
        Location = locationType
    };
}

static OrderSubItemPrepareLot NewShipmentLot(string lotStatus, string locationType, string createdByAuthUserKey, string line)
{
    var subOrder = new OrderSubOrder
    {
        OrderId = 1,
        SubOrderNo = $"SO-1-{locationType}",
        LocationType = locationType,
        Order = new Order
        {
            OrderNo = "ORD-1",
            Line = line,
            CreatedByAuthUserKey = createdByAuthUserKey
        }
    };

    var subItem = new OrderSubItem
    {
        OrderItemId = 1,
        OrderSubOrderId = 1,
        OrderSubOrder = subOrder,
        PrepareLots = []
    };

    var lot = new OrderSubItemPrepareLot
    {
        LotNo = "LOT-1",
        PartNo = "PART-1",
        Qty = 1,
        Status = lotStatus,
        Location = locationType,
        OrderSubItem = subItem
    };

    subItem.PrepareLots.Add(lot);
    subOrder.SubItems = [subItem];
    return lot;
}

static void AssertTrue(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}

static void AssertFalse(bool condition, string message)
{
    if (condition)
    {
        throw new InvalidOperationException(message);
    }
}

static void AssertSequenceEqual<T>(IEnumerable<T> expected, IEnumerable<T> actual, string message)
{
    var expectedList = expected.ToList();
    var actualList = actual.ToList();

    if (expectedList.Count != actualList.Count || expectedList.Where((t, i) => !EqualityComparer<T>.Default.Equals(t, actualList[i])).Any())
    {
        throw new InvalidOperationException($"{message} Expected=[{string.Join(", ", expectedList)}], Actual=[{string.Join(", ", actualList)}]");
    }
}

internal sealed class CapturingHttpMessageHandler : HttpMessageHandler
{
    private readonly HttpResponseMessage response;

    public CapturingHttpMessageHandler(HttpResponseMessage response)
    {
        this.response = response;
    }

    public HttpRequestMessage? Request { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Request = request;
        return Task.FromResult(response);
    }
}

