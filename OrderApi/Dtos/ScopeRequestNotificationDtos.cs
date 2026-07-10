namespace OrderApi.Dtos;

public class ScopeRequestNotificationResponseDto
{
    public int Id { get; set; }
    public string Type { get; set; } = string.Empty;
    public int? ScopeRequestId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? ActionUrl { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ReadAt { get; set; }
}
