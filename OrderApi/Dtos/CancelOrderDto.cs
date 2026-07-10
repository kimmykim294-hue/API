namespace OrderApi.Dtos;

public class CancelOrderDto
{
    public string Reason { get; set; } = string.Empty;
    public DateTime? CancelAt { get; set; }
}
