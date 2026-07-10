using Npgsql;

var connectionString = args.Length > 0
    ? args[0]
    : "Host=127.0.0.1;Port=5432;Database=workorder;Username=postgres;Password=1234";

var runUntil = DateTime.UtcNow.AddMinutes(10);
var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

Console.WriteLine($"TMS watcher started at {DateTime.Now:yyyy-MM-dd HH:mm:ss}. Watching for 10 minutes.");

while (DateTime.UtcNow < runUntil)
{
    try
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();

        await PrintRecentTmsStateAsync(conn, seen);
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Watch error: {ex.GetType().Name}: {ex.Message}");
    }

    await Task.Delay(TimeSpan.FromSeconds(3));
}

Console.WriteLine($"TMS watcher stopped at {DateTime.Now:yyyy-MM-dd HH:mm:ss}.");

static async Task PrintRecentTmsStateAsync(NpgsqlConnection conn, HashSet<string> seen)
{
    await using var cmd = new NpgsqlCommand("""
        select
            o."Id" as order_id,
            o."OrderNo",
            o."CurrentStatus" as order_status,
            o."DropoffStation" as order_drop_name,
            o."DropoffStationCode" as order_drop_code,
            o."Station" as order_station,
            o."TmsDispatchSyncStatus" as order_tms_status,
            o."TmsDispatchLastError" as order_tms_error,
            o."TmsDispatchLastSyncAt" as order_tms_at,
            so."Id" as sub_order_id,
            so."SubOrderNo",
            so."CurrentStatus" as sub_order_status,
            so."TransportMode",
            so."PreparingAt",
            so."TmsOrderNo",
            so."TmsDispatchLastError" as sub_order_tms_error,
            si."Id" as sub_item_id,
            si."PickupLocation" as sub_item_pickup,
            oi."DropoffStation" as item_drop_name,
            oi."DropoffStationCode" as item_drop_code,
            oi."Station" as item_station,
            lot."Id" as lot_id,
            lot."LotNo",
            lot."PickupLocation" as lot_pickup,
            lot."Status" as lot_status,
            lot."CreatedAt" as lot_created_at
        from "OrderSubOrders" so
        join "Orders" o on o."Id" = so."OrderId"
        left join "OrderSubItems" si on si."OrderSubOrderId" = so."Id"
        left join "OrderItems" oi on oi."Id" = si."OrderItemId"
        left join "OrderSubItemPrepareLots" lot on lot."OrderSubItemId" = si."Id"
        where o."CreatedAt" >= now() - interval '30 minutes'
           or so."PreparingAt" >= now() - interval '30 minutes'
           or o."TmsDispatchLastSyncAt" >= now() - interval '30 minutes'
           or o."TmsDispatchLastError" is not null
           or so."TmsDispatchLastError" is not null
        order by greatest(
            coalesce(o."TmsDispatchLastSyncAt", '-infinity'::timestamp),
            coalesce(so."PreparingAt", '-infinity'::timestamp),
            coalesce(lot."CreatedAt", '-infinity'::timestamp),
            o."CreatedAt"
        ) desc, so."Id" desc, si."Id", lot."Id"
        limit 80;
        """, conn);

    await using var reader = await cmd.ExecuteReaderAsync();
    while (await reader.ReadAsync())
    {
        var orderNo = Text(reader, "OrderNo");
        var subOrderNo = Text(reader, "SubOrderNo");
        var lotNo = Text(reader, "LotNo");
        var key = $"{orderNo}|{subOrderNo}|{lotNo}|{Text(reader, "order_tms_status")}|{Text(reader, "order_tms_error")}|{Text(reader, "sub_order_tms_error")}";

        if (!seen.Add(key))
        {
            continue;
        }

        var resolvedPickup = NormalizePickupLocationCode(FirstFilled(Text(reader, "lot_pickup"), Text(reader, "sub_item_pickup")));
        var resolvedDrop = ResolveDropLocationCode(
            Text(reader, "TransportMode"),
            Text(reader, "item_station"),
            Text(reader, "order_station"),
            Text(reader, "item_drop_code"),
            Text(reader, "order_drop_code"),
            Text(reader, "item_drop_name")) ?? string.Empty;

        Console.WriteLine();
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Order={orderNo} SubOrder={subOrderNo} Lot={lotNo}");
        Console.WriteLine($"  status: order={Text(reader, "order_status")} subOrder={Text(reader, "sub_order_status")} transport={Text(reader, "TransportMode")} tms={Text(reader, "order_tms_status")}");
        Console.WriteLine($"  pickup: lot={Text(reader, "lot_pickup")} subItem={Text(reader, "sub_item_pickup")} resolvedPickupCode={resolvedPickup}");
        Console.WriteLine($"  drop: itemCode={Text(reader, "item_drop_code")} orderCode={Text(reader, "order_drop_code")} itemName={Text(reader, "item_drop_name")} orderName={Text(reader, "order_drop_name")} resolvedDropCode={resolvedDrop}");
        Console.WriteLine($"  tmsError(order): {Text(reader, "order_tms_error")}");
        Console.WriteLine($"  tmsError(sub): {Text(reader, "sub_order_tms_error")}");
    }
}

static string? FirstFilled(params string?[] values)
{
    return values
        .Select(value => value?.Trim())
        .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
}

static string? NormalizePickupLocationCode(string? pickupLocationCode)
{
    return pickupLocationCode?.Trim() switch
    {
        "WIP_Area" => "LOC-000166",
        "Busrun_Area" => "LOC-000167",
        var value when string.IsNullOrWhiteSpace(value) => null,
        var value => value
    };
}

static string? ResolveDropLocationCode(
    string? transportMode,
    string? itemStation,
    string? orderStation,
    string? itemDropoffCode,
    string? orderDropoffCode,
    string? itemDropoffName)
{
    var normalizedTransportMode = transportMode?.Trim().ToUpperInvariant();
    if (normalizedTransportMode == "AMR")
    {
        return FirstFilled(itemStation, orderStation, itemDropoffName, orderDropoffCode);
    }

    if (normalizedTransportMode is "MANUAL" or "FLEET")
    {
        return FirstFilled(itemDropoffCode, orderDropoffCode, itemDropoffName, itemStation, orderStation);
    }

    return FirstFilled(itemDropoffName, itemStation, orderStation);
}

static string Text(NpgsqlDataReader reader, string name)
{
    var ordinal = reader.GetOrdinal(name);
    return reader.IsDBNull(ordinal) ? "" : Convert.ToString(reader.GetValue(ordinal))?.Trim() ?? "";
}
