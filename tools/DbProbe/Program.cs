using Npgsql;

var cs = "Host=127.0.0.1;Port=5432;Database=workorder;Username=postgres;Password=1234";
await using var conn = new NpgsqlConnection(cs);
await conn.OpenAsync();

var queries = new (string Name, string Sql)[]
{
    ("queue", "SELECT \"OrderId\", \"EnqueuedAt\", \"UpdatedAt\" FROM \"OrderReadModelRefreshQueues\" WHERE \"OrderId\"=317"),
    ("timeline", "SELECT \"OrderId\", \"CancelAt\", \"CancelByName\", \"CancelReason\" FROM \"OrderTimelineSnapshots\" WHERE \"OrderId\"=317"),
    ("summary", "SELECT \"OrderId\", \"CurrentStatus\", \"CancelAt\", \"CancelByName\", \"CancelReason\", \"UpdatedAt\" FROM \"OrderSummarySnapshots\" WHERE \"OrderId\"=317"),
    ("orders", "SELECT column_name, data_type FROM information_schema.columns WHERE table_name = 'Orders' ORDER BY ordinal_position"),
    ("step_columns", "SELECT column_name, data_type FROM information_schema.columns WHERE table_name = 'OrderStepLogs' ORDER BY ordinal_position"),
    ("steps", "SELECT * FROM \"OrderStepLogs\" WHERE \"OrderId\"=317 ORDER BY \"Id\" DESC LIMIT 5")
    ,("suborders", "SELECT \"Id\", \"OrderId\", \"CurrentStatus\", \"CancelAt\", \"CancelByName\", \"CancelReason\", \"RejectAt\", \"RejectByName\", \"RejectReason\" FROM \"OrderSubOrders\" WHERE \"OrderId\"=317 ORDER BY \"Id\"")
};

foreach (var (name, sql) in queries)
{
    Console.WriteLine($"--- {name} ---");
    try
    {
        await using var cmd = new NpgsqlCommand(sql, conn);
        await using var reader = await cmd.ExecuteReaderAsync();

        var rows = new List<string>();
        while (await reader.ReadAsync())
        {
            var values = new string[reader.FieldCount];
            for (var i = 0; i < reader.FieldCount; i++)
            {
                values[i] = reader.IsDBNull(i) ? "NULL" : Convert.ToString(reader.GetValue(i)) ?? string.Empty;
            }

            rows.Add(string.Join(" | ", values));
        }

        if (rows.Count == 0)
        {
            Console.WriteLine("(no rows)");
        }
        else
        {
            foreach (var row in rows)
            {
                Console.WriteLine(row);
            }
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"{ex.GetType().Name}: {ex.Message}");
    }
}
