namespace OrderApi.Services.Common;

public enum ServiceResultType
{
    Success,
    NotFound,
    ValidationError
}

public record ServiceResult(ServiceResultType Type, string? ErrorMessage = null)
{
    public bool IsSuccess => Type == ServiceResultType.Success;
}

public record ServiceResult<T>(ServiceResultType Type, T? Data = default, string? ErrorMessage = null)
{
    public bool IsSuccess => Type == ServiceResultType.Success;
}
