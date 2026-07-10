using Microsoft.EntityFrameworkCore;
using OrderApi.Data;
using OrderApi.Models;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class OrderReadModelDirtyQueueService : IOrderReadModelDirtyQueueService
{
    private readonly AppDbContext _context;

    public OrderReadModelDirtyQueueService(AppDbContext context)
    {
        _context = context;
    }

    public async Task EnqueueOrderAsync(int orderId, CancellationToken cancellationToken = default)
    {
        await EnqueueOrdersAsync(new[] { orderId }, cancellationToken);
    }

    public async Task EnqueueOrdersAsync(IEnumerable<int> orderIds, CancellationToken cancellationToken = default)
    {
        var normalizedOrderIds = orderIds
            .Where(x => x > 0)
            .Distinct()
            .ToList();

        if (normalizedOrderIds.Count == 0)
        {
            return;
        }

        var now = DateTime.UtcNow;
        foreach (var orderId in normalizedOrderIds)
        {
            await _context.Database.ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO "OrderReadModelRefreshQueues" ("OrderId", "EnqueuedAt", "UpdatedAt")
                VALUES ({orderId}, {now}, {now})
                ON CONFLICT ("OrderId")
                DO UPDATE SET "UpdatedAt" = EXCLUDED."UpdatedAt";
                """,
                cancellationToken);
        }
    }
}
