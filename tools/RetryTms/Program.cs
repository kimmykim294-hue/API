using Npgsql;

var subOrderId = args.Length > 0 && int.TryParse(args[0], out var parsedId) ? parsedId : 441;
var connectionString = "Host=127.0.0.1;Port=5432;Database=workorder;Username=postgres;Password=1234";

await using var conn = new NpgsqlConnection(connectionString);
await conn.OpenAsync();

var subOrder = await LoadSubOrderAsync(conn, subOrderId);
if (subOrder is null)
{
    Console.WriteLine($"SubOrder {subOrderId} not found. Checking Order {subOrderId} instead...");
    var candidates = await LoadSubOrdersByOrderIdAsync(conn, subOrderId);
    if (candidates.Count == 0)
    {
        Console.WriteLine($"Order {subOrderId} not found or has no sub orders.");
        return;
    }

    foreach (var candidate in candidates)
    {
        Console.WriteLine($"SubOrder {candidate.Id}: Status={candidate.CurrentStatus}, WarehouseAssignedAt={candidate.WarehouseAssignedAt:O}, TmsOrderNo={candidate.TmsOrderNo ?? "-"}, TmsLastError={candidate.TmsDispatchLastError ?? "-"}");
    }

    subOrder = candidates.FirstOrDefault(x =>
        string.Equals(x.CurrentStatus, "PREPARING", StringComparison.OrdinalIgnoreCase) &&
        x.WarehouseAssignedAt.HasValue);

    if (subOrder is null)
    {
        Console.WriteLine("No PREPARING sub order is eligible for retry.");
        return;
    }

    Console.WriteLine($"Using SubOrder {subOrder.Id} for retry.");
}
else
{
    Console.WriteLine($"SubOrder {subOrder.Id}: Status={subOrder.CurrentStatus}, WarehouseAssignedAt={subOrder.WarehouseAssignedAt:O}, TmsOrderNo={subOrder.TmsOrderNo ?? "-"}, TmsLastError={subOrder.TmsDispatchLastError ?? "-"}");
}

var request = await LoadLatestSubmitPreparingRequestAsync(conn, subOrder.Id);
if (request is null)
{
    Console.WriteLine("No submit preparing request found. Listing all integration requests for this sub order...");
    var allRequests = await LoadAllIntegrationRequestsAsync(conn, subOrder.Id);
    if (allRequests.Count == 0)
    {
        Console.WriteLine("No integration requests found for this sub order.");
    }
    else
    {
        foreach (var row in allRequests)
        {
            Console.WriteLine($"Request {row.Id}: Type={row.RequestType}, Status={row.Status}, TmsStatus={row.TmsStatus ?? "-"}, WarehouseStatus={row.WarehouseStatus ?? "-"}, LastError={row.LastErrorMessage ?? "-"}");
        }
    }
    return;
}

Console.WriteLine($"Request {request.Id}: Status={request.Status}, TmsStatus={request.TmsStatus}, WarehouseStatus={request.WarehouseStatus}, LastError={request.LastErrorMessage ?? "-"}");

if (!string.Equals(subOrder.CurrentStatus, "PREPARING", StringComparison.OrdinalIgnoreCase))
{
    Console.WriteLine("SubOrder is not PREPARING, so retry was not applied.");
    return;
}

if (!subOrder.WarehouseAssignedAt.HasValue)
{
    Console.WriteLine("Warehouse assignment is not completed, so retry was not applied.");
    return;
}

if (string.Equals(request.Status, "SUCCEEDED", StringComparison.OrdinalIgnoreCase))
{
    Console.WriteLine("Request already succeeded, nothing to retry.");
    return;
}

var now = DateTime.UtcNow;
await using var tx = await conn.BeginTransactionAsync();

var updateRequest = conn.CreateCommand();
updateRequest.Transaction = tx;
updateRequest.CommandText = """
UPDATE "OrderIntegrationRequests"
SET "Status" = 'PENDING',
    "LockedAt" = NULL,
    "CompletedAt" = NULL,
    "TmsStatus" = 'PENDING',
    "TmsLockedAt" = NULL,
    "TmsCompletedAt" = NULL,
    "TmsLastErrorMessage" = NULL,
    "UpdatedAt" = @now
WHERE "Id" = @id;
""";
updateRequest.Parameters.AddWithValue("now", now);
updateRequest.Parameters.AddWithValue("id", request.Id);
var requestRows = await updateRequest.ExecuteNonQueryAsync();

var updateSubOrder = conn.CreateCommand();
updateSubOrder.Transaction = tx;
updateSubOrder.CommandText = """
UPDATE "OrderSubOrders"
SET "LastActivityAt" = @now,
    "UpdatedAt" = @now
WHERE "Id" = @id;
""";
updateSubOrder.Parameters.AddWithValue("now", now);
updateSubOrder.Parameters.AddWithValue("id", subOrder.Id);
var subOrderRows = await updateSubOrder.ExecuteNonQueryAsync();

await tx.CommitAsync();

Console.WriteLine($"Retry applied. Updated request rows={requestRows}, suborder rows={subOrderRows}.");

static async Task<SubOrderRow?> LoadSubOrderAsync(NpgsqlConnection conn, int subOrderId)
{
    await using var cmd = conn.CreateCommand();
    cmd.CommandText = """
SELECT "Id", "CurrentStatus", "WarehouseAssignedAt", "TmsOrderNo", "TmsDispatchLastError"
FROM "OrderSubOrders"
WHERE "Id" = @id;
""";
    cmd.Parameters.AddWithValue("id", subOrderId);

    await using var reader = await cmd.ExecuteReaderAsync();
    if (!await reader.ReadAsync())
    {
        return null;
    }

    return new SubOrderRow(
        reader.GetInt32(0),
        reader.GetString(1),
        reader.IsDBNull(2) ? null : reader.GetDateTime(2),
        reader.IsDBNull(3) ? null : reader.GetString(3),
        reader.IsDBNull(4) ? null : reader.GetString(4));
}

static async Task<RequestRow?> LoadLatestSubmitPreparingRequestAsync(NpgsqlConnection conn, int subOrderId)
{
    await using var cmd = conn.CreateCommand();
    cmd.CommandText = """
SELECT "Id", "Status", "TmsStatus", "WarehouseStatus", "LastErrorMessage"
FROM "OrderIntegrationRequests"
WHERE "SubOrderId" = @subOrderId
  AND "RequestType" = 'SUBMIT_PREPARING'
ORDER BY "CreatedAt" DESC, "Id" DESC
LIMIT 1;
""";
    cmd.Parameters.AddWithValue("subOrderId", subOrderId);

    await using var reader = await cmd.ExecuteReaderAsync();
    if (!await reader.ReadAsync())
    {
        return null;
    }

    return new RequestRow(
        reader.GetInt32(0),
        reader.GetString(1),
        reader.IsDBNull(2) ? null : reader.GetString(2),
        reader.IsDBNull(3) ? null : reader.GetString(3),
        reader.IsDBNull(4) ? null : reader.GetString(4));
}

static async Task<List<SubOrderRow>> LoadSubOrdersByOrderIdAsync(NpgsqlConnection conn, int orderId)
{
    await using var cmd = conn.CreateCommand();
    cmd.CommandText = """
SELECT "Id", "CurrentStatus", "WarehouseAssignedAt", "TmsOrderNo", "TmsDispatchLastError"
FROM "OrderSubOrders"
WHERE "OrderId" = @orderId
ORDER BY "Id";
""";
    cmd.Parameters.AddWithValue("orderId", orderId);

    var rows = new List<SubOrderRow>();
    await using var reader = await cmd.ExecuteReaderAsync();
    while (await reader.ReadAsync())
    {
        rows.Add(new SubOrderRow(
            reader.GetInt32(0),
            reader.GetString(1),
            reader.IsDBNull(2) ? null : reader.GetDateTime(2),
            reader.IsDBNull(3) ? null : reader.GetString(3),
            reader.IsDBNull(4) ? null : reader.GetString(4)));
    }

    return rows;
}

static async Task<List<RequestRowWithType>> LoadAllIntegrationRequestsAsync(NpgsqlConnection conn, int subOrderId)
{
    await using var cmd = conn.CreateCommand();
    cmd.CommandText = """
SELECT "Id", "RequestType", "Status", "TmsStatus", "WarehouseStatus", "LastErrorMessage"
FROM "OrderIntegrationRequests"
WHERE "SubOrderId" = @subOrderId
ORDER BY "CreatedAt" DESC, "Id" DESC;
""";
    cmd.Parameters.AddWithValue("subOrderId", subOrderId);

    var rows = new List<RequestRowWithType>();
    await using var reader = await cmd.ExecuteReaderAsync();
    while (await reader.ReadAsync())
    {
        rows.Add(new RequestRowWithType(
            reader.GetInt32(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.IsDBNull(3) ? null : reader.GetString(3),
            reader.IsDBNull(4) ? null : reader.GetString(4),
            reader.IsDBNull(5) ? null : reader.GetString(5)));
    }

    return rows;
}

record SubOrderRow(int Id, string CurrentStatus, DateTime? WarehouseAssignedAt, string? TmsOrderNo, string? TmsDispatchLastError);
record RequestRow(int Id, string Status, string? TmsStatus, string? WarehouseStatus, string? LastErrorMessage);
record RequestRowWithType(int Id, string RequestType, string Status, string? TmsStatus, string? WarehouseStatus, string? LastErrorMessage);
