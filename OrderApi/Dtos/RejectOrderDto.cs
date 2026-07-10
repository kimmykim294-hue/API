namespace OrderApi.Dtos;

public class RejectOrderDto
{
    public string Reason { get; set; } = string.Empty;
    public DateTime? RejectAt { get; set; }
}
