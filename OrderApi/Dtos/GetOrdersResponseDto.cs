namespace OrderApi.Dtos;

public class GetOrdersResponseDto
{
    public int Page { get; set; }

    public int PageSize { get; set; }

    public int Total { get; set; }

    public int TotalPages { get; set; }

    public List<GetOrderResponseDto> Data { get; set; } = new();
}
