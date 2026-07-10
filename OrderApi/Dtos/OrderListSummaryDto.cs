namespace OrderApi.Dtos;

public class OrderListSummaryDto
{
    public int Total { get; set; }

    public int Today { get; set; }

    public int TodoList { get; set; }

    public List<OrderStatusCountDto> StatusCounts { get; set; } = new();
}

public class OrderStatusCountDto
{
    public string Status { get; set; } = string.Empty;

    public int Count { get; set; }
}
