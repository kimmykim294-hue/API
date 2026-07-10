using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using OrderApi.Services.Common;

namespace OrderApi.Services.External.Warehouse;

public class WarehouseApiClient : IWarehouseApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;
    private readonly WarehouseApiOptions _options;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<WarehouseApiClient> _logger;

    public WarehouseApiClient(
        HttpClient httpClient,
        IOptions<WarehouseApiOptions> options,
        IHttpContextAccessor httpContextAccessor,
        ILogger<WarehouseApiClient> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
    }

    public async Task<ServiceResult<WarehouseLotsPageApiResponse>> GetWorkOrderLotsPageAsync(
        string workOrderNo,
        int page,
        CancellationToken cancellationToken = default)
    {
        var endpointTemplate = _options.OnHandEndpoint;
        if (string.IsNullOrWhiteSpace(endpointTemplate))
        {
            return new ServiceResult<WarehouseLotsPageApiResponse>(
                ServiceResultType.ValidationError,
                ErrorMessage: "WarehouseApi:OnHandEndpoint is not configured.");
        }

        var endpoint = endpointTemplate
            .Replace("{workOrderNo}", Uri.EscapeDataString(workOrderNo))
            .Replace("{page}", page.ToString());

        return await SendGetAsync<WarehouseLotsPageApiResponse>(
            endpoint,
            "GetWorkOrderLotsPage",
            "Warehouse API",
            cancellationToken);
    }

    public async Task<ServiceResult<WarehouseMasterWorkOrdersApiResponse>> GetMasterWorkOrdersPageAsync(
        string workOrderNo,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        return await SearchMasterWorkOrdersPageAsync(
            workOrderNo,
            model: null,
            line: null,
            status: null,
            page,
            pageSize,
            cancellationToken);
    }

    public async Task<ServiceResult<WarehouseMasterWorkOrdersApiResponse>> SearchMasterWorkOrdersPageAsync(
        string? moNumber,
        string? model,
        string? line,
        string? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var endpointTemplate = _options.MasterWorkOrdersEndpoint;
        if (string.IsNullOrWhiteSpace(endpointTemplate))
        {
            return new ServiceResult<WarehouseMasterWorkOrdersApiResponse>(
                ServiceResultType.ValidationError,
                ErrorMessage: "WarehouseApi:MasterWorkOrdersEndpoint is not configured.");
        }

        var normalizedMoNumber = moNumber?.Trim() ?? string.Empty;
        var normalizedModel = model?.Trim() ?? string.Empty;
        var normalizedLine = line?.Trim() ?? string.Empty;
        var normalizedStatus = status?.Trim() ?? string.Empty;

        var endpoint = endpointTemplate
            .Replace("{workOrderNo}", Uri.EscapeDataString(normalizedMoNumber))
            .Replace("{moNumber}", Uri.EscapeDataString(normalizedMoNumber))
            .Replace("{model}", Uri.EscapeDataString(normalizedModel))
            .Replace("{line}", Uri.EscapeDataString(normalizedLine))
            .Replace("{status}", Uri.EscapeDataString(normalizedStatus))
            .Replace("{page}", page.ToString())
            .Replace("{pageSize}", pageSize.ToString());

        endpoint = AppendQueryParamIfMissing(endpoint, endpointTemplate, "moNumber", normalizedMoNumber);
        endpoint = AppendQueryParamIfMissing(endpoint, endpointTemplate, "model", normalizedModel);
        endpoint = AppendQueryParamIfMissing(endpoint, endpointTemplate, "line", normalizedLine);
        endpoint = AppendQueryParamIfMissing(endpoint, endpointTemplate, "status", normalizedStatus);

        return await SendGetAsync<WarehouseMasterWorkOrdersApiResponse>(
            endpoint,
            "GetMasterWorkOrdersPage",
            "Warehouse master workorders API",
            cancellationToken);
    }

    private static string AppendQueryParamIfMissing(string endpoint, string endpointTemplate, string name, string value)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            endpointTemplate.Contains($"{name}=", StringComparison.OrdinalIgnoreCase) ||
            endpointTemplate.Contains($"{{{name}}}", StringComparison.OrdinalIgnoreCase))
        {
            return endpoint;
        }

        var separator = endpoint.Contains('?', StringComparison.Ordinal) ? "&" : "?";
        return $"{endpoint}{separator}{Uri.EscapeDataString(name)}={Uri.EscapeDataString(value)}";
    }

    public async Task<ServiceResult<WarehouseMasterLocationsApiResponse>> GetMasterLocationsPageAsync(
        int type,
        int page,
        int pageSize,
        string? search = null,
        bool? isActive = true,
        CancellationToken cancellationToken = default)
    {
        var endpointTemplate = _options.MasterLocationsEndpoint;
        if (string.IsNullOrWhiteSpace(endpointTemplate))
        {
            return new ServiceResult<WarehouseMasterLocationsApiResponse>(
                ServiceResultType.ValidationError,
                ErrorMessage: "WarehouseApi:MasterLocationsEndpoint is not configured.");
        }

        var safePage = page <= 0 ? 1 : page;
        var safePageSize = pageSize <= 0 ? Math.Max(1, _options.MasterLocationsPageSize) : pageSize;

        var endpoint = endpointTemplate
            .Replace("{type}", type.ToString())
            .Replace("{page}", safePage.ToString())
            .Replace("{pageSize}", safePageSize.ToString());

        if (!string.IsNullOrWhiteSpace(search))
        {
            endpoint = endpoint.Contains("{search}", StringComparison.Ordinal)
                ? endpoint.Replace("{search}", Uri.EscapeDataString(search.Trim()))
                : endpoint.Contains("?", StringComparison.Ordinal)
                    ? $"{endpoint}&search={Uri.EscapeDataString(search.Trim())}"
                    : $"{endpoint}?search={Uri.EscapeDataString(search.Trim())}";
        }
        else if (endpoint.Contains("{search}", StringComparison.Ordinal))
        {
            endpoint = endpoint.Replace("{search}", string.Empty);
        }

        if (isActive.HasValue)
        {
            var activeValue = isActive.Value ? "true" : "false";
            endpoint = endpoint.Contains("{isActive}", StringComparison.Ordinal)
                ? endpoint.Replace("{isActive}", activeValue)
                : endpoint.Contains("?", StringComparison.Ordinal)
                    ? $"{endpoint}&isActive={activeValue}"
                    : $"{endpoint}?isActive={activeValue}";
        }
        else if (endpoint.Contains("{isActive}", StringComparison.Ordinal))
        {
            endpoint = endpoint.Replace("{isActive}", string.Empty);
        }

        return await SendGetAsync<WarehouseMasterLocationsApiResponse>(
            endpoint,
            "GetMasterLocationsPage",
            "Warehouse master locations API",
            cancellationToken);
    }

    public async Task<ServiceResult<WarehouseStockSummaryApiResponse>> GetStockSummaryByWorkOrderAsync(
        WarehouseGetStockSummaryApiRequest requestBody,
        CancellationToken cancellationToken = default)
    {
        var endpoint = _options.GetStockSummaryEndpoint;
        if (string.IsNullOrWhiteSpace(endpoint))
        {
            return new ServiceResult<WarehouseStockSummaryApiResponse>(
                ServiceResultType.ValidationError,
                ErrorMessage: "WarehouseApi:GetStockSummaryEndpoint is not configured.");
        }

        if (requestBody == null ||
            string.IsNullOrWhiteSpace(requestBody.WorkOrder))
        {
            return new ServiceResult<WarehouseStockSummaryApiResponse>(
                ServiceResultType.ValidationError,
                ErrorMessage: "workOrder is required.");
        }

        return await SendPostAsync<WarehouseStockSummaryApiResponse>(
            endpoint,
            requestBody,
            "GetStockSummaryByWorkOrder",
            "Warehouse stock-summary API",
            idempotencyKey: BuildRequestHash(requestBody),
            cancellationToken);
    }

    public async Task<ServiceResult<WarehouseMaterialRequestsApiResponse>> CreateMaterialRequestAsync(
        WarehouseMaterialRequestsApiRequest requestBody,
        CancellationToken cancellationToken = default)
    {
        var endpoint = _options.MaterialRequestsEndpoint;
        if (string.IsNullOrWhiteSpace(endpoint))
        {
            return new ServiceResult<WarehouseMaterialRequestsApiResponse>(
                ServiceResultType.ValidationError,
                ErrorMessage: "WarehouseApi:MaterialRequestsEndpoint is not configured.");
        }

        if (requestBody == null || requestBody.Items.Count == 0)
        {
            return new ServiceResult<WarehouseMaterialRequestsApiResponse>(
                ServiceResultType.ValidationError,
                ErrorMessage: "items are required.");
        }

        return await SendPostAsync<WarehouseMaterialRequestsApiResponse>(
            endpoint,
            requestBody,
            "CreateMaterialRequest",
            "Warehouse material requests API",
            idempotencyKey: BuildRequestHash(requestBody),
            cancellationToken);
    }

    public async Task<ServiceResult<WarehouseLotChangeStatusApiResponse>> ChangeLotStatusAsync(
        WarehouseLotChangeStatusApiRequest requestBody,
        CancellationToken cancellationToken = default)
    {
        var endpoint = string.IsNullOrWhiteSpace(_options.LotChangeStatusEndpoint)
            ? "/inventory/lot/change-status"
            : _options.LotChangeStatusEndpoint;

        if (requestBody == null ||
            string.IsNullOrWhiteSpace(requestBody.LotNo))
        {
            return new ServiceResult<WarehouseLotChangeStatusApiResponse>(
                ServiceResultType.ValidationError,
                ErrorMessage: "lotNo is required.");
        }

        return await SendPostAsync<WarehouseLotChangeStatusApiResponse>(
            endpoint,
            requestBody,
            "ChangeLotStatus",
            "Warehouse lot change-status API",
            idempotencyKey: BuildRequestHash(requestBody),
            cancellationToken);
    }

    public async Task<ServiceResult<WarehouseMaterialRequestAssignApiResponse>> AssignMaterialRequestAsync(
        WarehouseMaterialRequestAssignApiRequest requestBody,
        IReadOnlyCollection<WarehouseMaterialRequestAssignImageApiItem>? images = null,
        string? authorizationHeader = null,
        CancellationToken cancellationToken = default)
    {
        var endpoint = _options.MaterialRequestsAssignEndpoint;
        if (string.IsNullOrWhiteSpace(endpoint))
        {
            return new ServiceResult<WarehouseMaterialRequestAssignApiResponse>(
                ServiceResultType.ValidationError,
                ErrorMessage: "WarehouseApi:MaterialRequestsAssignEndpoint is not configured.");
        }

        if (requestBody == null ||
            requestBody.Commands.Count == 0)
        {
            return new ServiceResult<WarehouseMaterialRequestAssignApiResponse>(
                ServiceResultType.ValidationError,
                ErrorMessage: "commands are required.");
        }

        var normalizedImages = images?
            .Where(x => x != null && x.Content.Length > 0)
            .Select(x => new WarehouseMaterialRequestAssignImageApiItem
            {
                FileName = string.IsNullOrWhiteSpace(x.FileName) ? "image.jpg" : x.FileName.Trim(),
                ContentType = string.IsNullOrWhiteSpace(x.ContentType) ? "application/octet-stream" : x.ContentType,
                Content = x.Content
            })
            .ToList();

        return await SendMultipartPostAsync<WarehouseMaterialRequestAssignApiResponse>(
            endpoint,
            requestBody,
            normalizedImages,
            "AssignMaterialRequest",
            "Warehouse material request assign API",
            idempotencyKey: null,
            authorizationHeader,
            cancellationToken);
    }

    public async Task<ServiceResult<WarehouseLotsPageApiResponse>> SearchInventoryLotsAsync(
        WarehouseInventoryLotsApiRequest requestBody,
        CancellationToken cancellationToken = default)
    {
        var endpoint = string.IsNullOrWhiteSpace(_options.InventoryLotsEndpoint)
            ? "/inventory/lots"
            : _options.InventoryLotsEndpoint;

        if (requestBody == null ||
            string.IsNullOrWhiteSpace(requestBody.PartNo) ||
            string.IsNullOrWhiteSpace(requestBody.WorkOrder) ||
            string.IsNullOrWhiteSpace(requestBody.LocationType))
        {
            return new ServiceResult<WarehouseLotsPageApiResponse>(
                ServiceResultType.ValidationError,
                ErrorMessage: "partNo, workOrder and locationType are required.");
        }

        return await SendPostAsync<WarehouseLotsPageApiResponse>(
            endpoint,
            requestBody,
            "SearchInventoryLots",
            "Warehouse inventory lots API",
            idempotencyKey: null,
            cancellationToken);
    }

    public async Task<ServiceResult<WarehouseLotDetailApiResponse>> GetLotByLotNoAsync(
        string lotNo,
        CancellationToken cancellationToken = default)
    {
        var endpointTemplate = _options.LotEndpoint;
        if (string.IsNullOrWhiteSpace(endpointTemplate))
        {
            return new ServiceResult<WarehouseLotDetailApiResponse>(
                ServiceResultType.ValidationError,
                ErrorMessage: "WarehouseApi:LotEndpoint is not configured.");
        }

        var normalizedLotNo = lotNo.Trim();
        if (string.IsNullOrWhiteSpace(normalizedLotNo))
        {
            return new ServiceResult<WarehouseLotDetailApiResponse>(
                ServiceResultType.ValidationError,
                ErrorMessage: "Lot number is required.");
        }

        var endpoint = endpointTemplate
            .Replace("{lotNo}", Uri.EscapeDataString(normalizedLotNo));

        return await SendGetAsync<WarehouseLotDetailApiResponse>(
            endpoint,
            "GetLotByLotNo",
            "Warehouse lot API",
            cancellationToken);
    }

    public async Task<ServiceResult<List<WarehouseReservationApiItem>>> GetReservationsByLinkOrderNoAsync(
        string linkOrderNo,
        CancellationToken cancellationToken = default)
    {
        var endpointTemplate = _options.ReservationsEndpoint;
        if (string.IsNullOrWhiteSpace(endpointTemplate))
        {
            return new ServiceResult<List<WarehouseReservationApiItem>>(
                ServiceResultType.ValidationError,
                ErrorMessage: "WarehouseApi:ReservationsEndpoint is not configured.");
        }

        var normalizedLinkOrderNo = linkOrderNo.Trim();
        if (string.IsNullOrWhiteSpace(normalizedLinkOrderNo))
        {
            return new ServiceResult<List<WarehouseReservationApiItem>>(
                ServiceResultType.ValidationError,
                ErrorMessage: "Link order number is required.");
        }

        var endpoint = endpointTemplate.Contains("{linkOrderNo}", StringComparison.Ordinal)
            ? endpointTemplate.Replace("{linkOrderNo}", Uri.EscapeDataString(normalizedLinkOrderNo))
            : endpointTemplate.Contains("?", StringComparison.Ordinal)
                ? $"{endpointTemplate}&linkOrderNo={Uri.EscapeDataString(normalizedLinkOrderNo)}"
                : $"{endpointTemplate}?linkOrderNo={Uri.EscapeDataString(normalizedLinkOrderNo)}";

        return await SendGetAsync<List<WarehouseReservationApiItem>>(
            endpoint,
            "GetReservationsByLinkOrderNo",
            "Warehouse reservations API",
            cancellationToken);
    }

    public async Task<ServiceResult<WarehouseReserveApiResponse>> ReserveAsync(
        WarehouseReserveApiRequest requestBody,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        var endpoint = _options.ReserveEndpoint;
        if (string.IsNullOrWhiteSpace(endpoint))
        {
            return new ServiceResult<WarehouseReserveApiResponse>(
                ServiceResultType.ValidationError,
                ErrorMessage: "WarehouseApi:ReserveEndpoint is not configured.");
        }

        return await SendPostAsync<WarehouseReserveApiResponse>(
            endpoint,
            requestBody,
            "Reserve",
            "Warehouse reserve API",
            idempotencyKey ?? BuildRequestHash(requestBody),
            cancellationToken);
    }

    public async Task<ServiceResult<WarehouseReleaseReservationApiResponse>> ReleaseReservationAsync(
        string reservationId,
        CancellationToken cancellationToken = default)
    {
        var endpointTemplate = _options.ReleaseReservationEndpoint;
        if (string.IsNullOrWhiteSpace(endpointTemplate))
        {
            return new ServiceResult<WarehouseReleaseReservationApiResponse>(
                ServiceResultType.ValidationError,
                ErrorMessage: "WarehouseApi:ReleaseReservationEndpoint is not configured.");
        }

        var normalizedReservationId = reservationId.Trim();
        if (string.IsNullOrWhiteSpace(normalizedReservationId))
        {
            return new ServiceResult<WarehouseReleaseReservationApiResponse>(
                ServiceResultType.ValidationError,
                ErrorMessage: "Reservation id is required.");
        }

        var endpoint = endpointTemplate.Contains("{id}", StringComparison.Ordinal)
            ? endpointTemplate.Replace("{id}", Uri.EscapeDataString(normalizedReservationId))
            : $"{endpointTemplate.TrimEnd('/')}/{Uri.EscapeDataString(normalizedReservationId)}";

        using var response = await SendPostWithoutBodyWithRetryAsync(
            endpoint,
            "ReleaseReservation",
            "Warehouse release reservation API",
            cancellationToken,
            idempotencyKey: BuildIdempotencyKey("release", reservationId));

        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

        return new ServiceResult<WarehouseReleaseReservationApiResponse>(
            ServiceResultType.Success,
            new WarehouseReleaseReservationApiResponse
            {
                Message = ParseWarehouseMessage(responseBody) ?? "Released",
                RawResponse = string.IsNullOrWhiteSpace(responseBody) ? null : responseBody
            });
    }

    public async Task<ServiceResult<WarehouseTransferApiResponse>> TransferAsync(
        WarehouseTransferApiRequest requestBody,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        var endpoint = _options.TransferEndpoint;
        if (string.IsNullOrWhiteSpace(endpoint))
        {
            return new ServiceResult<WarehouseTransferApiResponse>(
                ServiceResultType.ValidationError,
                ErrorMessage: "WarehouseApi:TransferEndpoint is not configured.");
        }

        using var response = await SendPostWithRetryAsync(
            endpoint,
            requestBody,
            "Transfer",
            "Warehouse transfer API",
            cancellationToken,
            idempotencyKey: idempotencyKey ?? BuildRequestHash(requestBody));

        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

        return new ServiceResult<WarehouseTransferApiResponse>(
            ServiceResultType.Success,
            new WarehouseTransferApiResponse
            {
                Success = ParseWarehouseSuccess(responseBody),
                Message = ParseWarehouseMessage(responseBody) ?? string.Empty,
                RawResponse = string.IsNullOrWhiteSpace(responseBody) ? null : responseBody
            });
    }

    private async Task<ServiceResult<TResponse>> SendGetAsync<TResponse>(
        string endpoint,
        string operationName,
        string sourceName,
        CancellationToken cancellationToken)
        where TResponse : class
    {
        var attempts = Math.Max(1, _options.MaxRetryAttempts + 1);
        Exception? lastException = null;
        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            HttpResponseMessage response;
            var startedAt = DateTime.UtcNow;
            var startedTick = Environment.TickCount64;
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
                ForwardAuthorizationHeader(request);
                _logger.LogDebug(
                    "WH {Operation} -> {Method} {Endpoint} attempt {Attempt}/{Attempts} started at {StartedAtUtc}",
                    operationName,
                    "GET",
                    endpoint,
                    attempt,
                    attempts,
                    startedAt);
                response = await _httpClient.SendAsync(request, cancellationToken);
            }
            catch (Exception ex)
            {
                lastException = ex;
                _logger.LogWarning(
                    ex,
                    "WH {Operation} failed before response after {ElapsedMs}ms on attempt {Attempt}/{Attempts}.",
                    operationName,
                    GetElapsedMilliseconds(startedTick),
                    attempt,
                    attempts);
                if (attempt >= attempts)
                {
                    return new ServiceResult<TResponse>(
                        ServiceResultType.ValidationError,
                        ErrorMessage: $"{sourceName} request failed: {ex.Message}");
                }

                await DelayBeforeRetryAsync(cancellationToken);
                continue;
            }

            if (ShouldRetry(response.StatusCode) && attempt < attempts)
            {
                _logger.LogWarning(
                    "WH {Operation} returned HTTP {StatusCode} after {ElapsedMs}ms on attempt {Attempt}/{Attempts}. Retrying...",
                    operationName,
                    (int)response.StatusCode,
                    GetElapsedMilliseconds(startedTick),
                    attempt,
                    attempts);
                response.Dispose();
                await DelayBeforeRetryAsync(cancellationToken);
                continue;
            }

            if (!response.IsSuccessStatusCode)
            {
                var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
                var responseDetails = BuildResponseErrorDetails(response, responseBody);
                _logger.LogWarning(
                    "WH {Operation} returned HTTP {StatusCode} after {ElapsedMs}ms on attempt {Attempt}/{Attempts}. ResponseLength={ResponseLength}. ResponseDetails={ResponseDetails}",
                    operationName,
                    (int)response.StatusCode,
                    GetElapsedMilliseconds(startedTick),
                    attempt,
                    attempts,
                    responseBody.Length,
                    responseDetails);
                return new ServiceResult<TResponse>(
                    ServiceResultType.ValidationError,
                    ErrorMessage: $"{sourceName} returned {(int)response.StatusCode}: {responseDetails}");
            }

            try
            {
                var json = await response.Content.ReadAsStringAsync(cancellationToken);
                var payload = JsonSerializer.Deserialize<TResponse>(json, JsonOptions);

                if (payload == null)
                {
                    _logger.LogWarning(
                        "WH {Operation} returned empty payload after {ElapsedMs}ms.",
                        operationName,
                        GetElapsedMilliseconds(startedTick));
                    return new ServiceResult<TResponse>(
                        ServiceResultType.ValidationError,
                        ErrorMessage: $"{sourceName} response parse failed: empty payload.");
                }

                _logger.LogDebug(
                    "WH {Operation} completed with HTTP {StatusCode} in {ElapsedMs}ms on attempt {Attempt}/{Attempts}. ResponseLength={ResponseLength}",
                    operationName,
                    (int)response.StatusCode,
                    GetElapsedMilliseconds(startedTick),
                    attempt,
                    attempts,
                    json.Length);
                return new ServiceResult<TResponse>(ServiceResultType.Success, payload);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "WH {Operation} response parse failed after {ElapsedMs}ms on attempt {Attempt}/{Attempts}.",
                    operationName,
                    GetElapsedMilliseconds(startedTick),
                    attempt,
                    attempts);
                return new ServiceResult<TResponse>(
                    ServiceResultType.ValidationError,
                    ErrorMessage: $"{sourceName} response parse failed: {ex.Message}");
            }
        }

        return new ServiceResult<TResponse>(
            ServiceResultType.ValidationError,
            ErrorMessage: $"{sourceName} request failed: {lastException?.Message ?? "Unknown error"}");
    }

    private async Task<ServiceResult<TResponse>> SendPostAsync<TResponse>(
        string endpoint,
        object requestBody,
        string operationName,
        string sourceName,
        string? idempotencyKey,
        CancellationToken cancellationToken)
        where TResponse : class
    {
        var attempts = Math.Max(1, _options.MaxRetryAttempts + 1);
        Exception? lastException = null;
        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            HttpResponseMessage response;
            var startedAt = DateTime.UtcNow;
            var startedTick = Environment.TickCount64;
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
                {
                    Content = JsonContent.Create(requestBody)
                };

                ForwardAuthorizationHeader(request);
                AddIdempotencyKey(request, idempotencyKey);
                _logger.LogInformation(
                    "WH {Operation} -> {Method} {Endpoint} attempt {Attempt}/{Attempts} started at {StartedAtUtc}",
                    operationName,
                    "POST",
                    endpoint,
                    attempt,
                    attempts,
                    startedAt);
                response = await _httpClient.SendAsync(request, cancellationToken);
            }
            catch (Exception ex)
            {
                lastException = ex;
                _logger.LogWarning(
                    ex,
                    "WH {Operation} failed before response after {ElapsedMs}ms on attempt {Attempt}/{Attempts}.",
                    operationName,
                    GetElapsedMilliseconds(startedTick),
                    attempt,
                    attempts);
                if (attempt >= attempts)
                {
                    return new ServiceResult<TResponse>(
                        ServiceResultType.ValidationError,
                        ErrorMessage: $"{sourceName} request failed: {ex.Message}");
                }

                await DelayBeforeRetryAsync(cancellationToken);
                continue;
            }

            if (ShouldRetry(response.StatusCode) && attempt < attempts)
            {
                _logger.LogWarning(
                    "WH {Operation} returned HTTP {StatusCode} after {ElapsedMs}ms on attempt {Attempt}/{Attempts}. Retrying...",
                    operationName,
                    (int)response.StatusCode,
                    GetElapsedMilliseconds(startedTick),
                    attempt,
                    attempts);
                response.Dispose();
                await DelayBeforeRetryAsync(cancellationToken);
                continue;
            }

            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "WH {Operation} returned HTTP {StatusCode} after {ElapsedMs}ms on attempt {Attempt}/{Attempts}. ResponseLength={ResponseLength}",
                    operationName,
                    (int)response.StatusCode,
                    GetElapsedMilliseconds(startedTick),
                    attempt,
                    attempts,
                    responseBody.Length);
                return new ServiceResult<TResponse>(
                    ServiceResultType.ValidationError,
                    ErrorMessage: $"{sourceName} returned {(int)response.StatusCode}: {responseBody}");
            }

            try
            {
                var payload = JsonSerializer.Deserialize<TResponse>(responseBody, JsonOptions);

                if (payload == null)
                {
                    _logger.LogWarning(
                        "WH {Operation} returned empty payload after {ElapsedMs}ms on attempt {Attempt}/{Attempts}.",
                        operationName,
                        GetElapsedMilliseconds(startedTick),
                        attempt,
                        attempts);
                    return new ServiceResult<TResponse>(
                        ServiceResultType.ValidationError,
                        ErrorMessage: $"{sourceName} response parse failed: empty payload.");
                }

                _logger.LogInformation(
                    "WH {Operation} completed with HTTP {StatusCode} in {ElapsedMs}ms on attempt {Attempt}/{Attempts}. ResponseLength={ResponseLength}",
                    operationName,
                    (int)response.StatusCode,
                    GetElapsedMilliseconds(startedTick),
                    attempt,
                    attempts,
                    responseBody.Length);
                return new ServiceResult<TResponse>(ServiceResultType.Success, payload);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "WH {Operation} response parse failed after {ElapsedMs}ms on attempt {Attempt}/{Attempts}.",
                    operationName,
                    GetElapsedMilliseconds(startedTick),
                    attempt,
                    attempts);
                return new ServiceResult<TResponse>(
                    ServiceResultType.ValidationError,
                    ErrorMessage: $"{sourceName} response parse failed: {ex.Message}");
            }
        }

        return new ServiceResult<TResponse>(
            ServiceResultType.ValidationError,
            ErrorMessage: $"{sourceName} request failed: {lastException?.Message ?? "Unknown error"}");
    }

    private async Task<ServiceResult<TResponse>> SendMultipartPostAsync<TResponse>(
        string endpoint,
        object requestBody,
        IReadOnlyCollection<WarehouseMaterialRequestAssignImageApiItem>? images,
        string operationName,
        string sourceName,
        string? idempotencyKey,
        string? authorizationHeader,
        CancellationToken cancellationToken)
        where TResponse : class
    {
        var attempts = Math.Max(1, _options.MaxRetryAttempts + 1);
        Exception? lastException = null;
        var requestJson = JsonSerializer.Serialize(requestBody, JsonOptions);

        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            HttpResponseMessage response;
            var startedAt = DateTime.UtcNow;
            var startedTick = Environment.TickCount64;
            try
            {
                var requestEndpoint = endpoint.Contains("requestJson=", StringComparison.OrdinalIgnoreCase)
                    ? endpoint
                    : endpoint.Contains("?", StringComparison.Ordinal)
                        ? $"{endpoint}&requestJson={Uri.EscapeDataString(requestJson)}"
                        : $"{endpoint}?requestJson={Uri.EscapeDataString(requestJson)}";

                using var content = new MultipartFormDataContent();
                if (images != null)
                {
                    foreach (var image in images.Where(x => x.Content.Length > 0))
                    {
                        var fileContent = new ByteArrayContent(image.Content);
                        fileContent.Headers.ContentType = new MediaTypeHeaderValue(image.ContentType ?? "application/octet-stream");
                        content.Add(fileContent, "Images", image.FileName);
                    }
                }

                _logger.LogInformation(
                    "WH {Operation} multipart payload. RequestJson={RequestJson}, ImageCount={ImageCount}, Images={Images}",
                    operationName,
                    requestJson,
                    images?.Count(x => x.Content.Length > 0) ?? 0,
                    images == null
                        ? string.Empty
                        : string.Join(", ", images
                            .Where(x => x.Content.Length > 0)
                            .Select(x => $"{x.FileName}|{x.ContentType}|{x.Content.Length}")));

                using var request = new HttpRequestMessage(HttpMethod.Post, requestEndpoint)
                {
                    Content = content
                };

                ForwardAuthorizationHeader(request, authorizationHeader);
                AddIdempotencyKey(request, idempotencyKey);
                _logger.LogInformation(
                    "WH {Operation} -> {Method} {Endpoint} attempt {Attempt}/{Attempts} started at {StartedAtUtc}",
                    operationName,
                    "POST",
                    requestEndpoint,
                    attempt,
                    attempts,
                    startedAt);
                response = await _httpClient.SendAsync(request, cancellationToken);
            }
            catch (Exception ex)
            {
                lastException = ex;
                _logger.LogWarning(
                    ex,
                    "WH {Operation} failed before response after {ElapsedMs}ms on attempt {Attempt}/{Attempts}.",
                    operationName,
                    GetElapsedMilliseconds(startedTick),
                    attempt,
                    attempts);
                if (attempt >= attempts)
                {
                    return new ServiceResult<TResponse>(
                        ServiceResultType.ValidationError,
                        ErrorMessage: $"{sourceName} request failed: {ex.Message}");
                }

                await DelayBeforeRetryAsync(cancellationToken);
                continue;
            }

            if (ShouldRetry(response.StatusCode) && attempt < attempts)
            {
                _logger.LogWarning(
                    "WH {Operation} returned HTTP {StatusCode} after {ElapsedMs}ms on attempt {Attempt}/{Attempts}. Retrying...",
                    operationName,
                    (int)response.StatusCode,
                    GetElapsedMilliseconds(startedTick),
                    attempt,
                    attempts);
                response.Dispose();
                await DelayBeforeRetryAsync(cancellationToken);
                continue;
            }

            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var responseDetails = BuildResponseErrorDetails(response, responseBody);
                _logger.LogWarning(
                    "WH {Operation} returned HTTP {StatusCode} after {ElapsedMs}ms on attempt {Attempt}/{Attempts}. ResponseLength={ResponseLength}. ResponseDetails={ResponseDetails}",
                    operationName,
                    (int)response.StatusCode,
                    GetElapsedMilliseconds(startedTick),
                    attempt,
                    attempts,
                    responseBody.Length,
                    responseDetails);
                return new ServiceResult<TResponse>(
                    ServiceResultType.ValidationError,
                    ErrorMessage: $"{sourceName} returned {(int)response.StatusCode}: {responseDetails}");
            }

            try
            {
                var payload = JsonSerializer.Deserialize<TResponse>(responseBody, JsonOptions);

                if (payload == null)
                {
                    _logger.LogWarning(
                        "WH {Operation} returned empty payload after {ElapsedMs}ms on attempt {Attempt}/{Attempts}.",
                        operationName,
                        GetElapsedMilliseconds(startedTick),
                        attempt,
                        attempts);
                    return new ServiceResult<TResponse>(
                        ServiceResultType.ValidationError,
                        ErrorMessage: $"{sourceName} response parse failed: empty payload.");
                }

                _logger.LogInformation(
                    "WH {Operation} completed with HTTP {StatusCode} in {ElapsedMs}ms on attempt {Attempt}/{Attempts}. ResponseLength={ResponseLength}",
                    operationName,
                    (int)response.StatusCode,
                    GetElapsedMilliseconds(startedTick),
                    attempt,
                    attempts,
                    responseBody.Length);
                return new ServiceResult<TResponse>(ServiceResultType.Success, payload);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "WH {Operation} response parse failed after {ElapsedMs}ms on attempt {Attempt}/{Attempts}.",
                    operationName,
                    GetElapsedMilliseconds(startedTick),
                    attempt,
                    attempts);
                return new ServiceResult<TResponse>(
                    ServiceResultType.ValidationError,
                    ErrorMessage: $"{sourceName} response parse failed: {ex.Message}");
            }
        }

        return new ServiceResult<TResponse>(
            ServiceResultType.ValidationError,
            ErrorMessage: $"{sourceName} request failed: {lastException?.Message ?? "Unknown error"}");
    }

    private async Task<HttpResponseMessage> SendPostWithoutBodyWithRetryAsync(
        string endpoint,
        string operationName,
        string sourceName,
        CancellationToken cancellationToken,
        string? idempotencyKey = null)
    {
        var attempts = Math.Max(1, _options.MaxRetryAttempts + 1);
        Exception? lastException = null;

        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            HttpResponseMessage response;
            var startedAt = DateTime.UtcNow;
            var startedTick = Environment.TickCount64;
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
                ForwardAuthorizationHeader(request);
                AddIdempotencyKey(request, idempotencyKey);
                _logger.LogInformation(
                    "WH {Operation} -> {Method} {Endpoint} attempt {Attempt}/{Attempts} started at {StartedAtUtc}",
                    operationName,
                    "POST",
                    endpoint,
                    attempt,
                    attempts,
                    startedAt);
                response = await _httpClient.SendAsync(request, cancellationToken);
            }
            catch (Exception ex)
            {
                lastException = ex;
                _logger.LogWarning(
                    ex,
                    "WH {Operation} failed before response after {ElapsedMs}ms on attempt {Attempt}/{Attempts}.",
                    operationName,
                    GetElapsedMilliseconds(startedTick),
                    attempt,
                    attempts);
                if (attempt >= attempts)
                {
                    throw new InvalidOperationException($"{sourceName} request failed: {ex.Message}", ex);
                }

                await DelayBeforeRetryAsync(cancellationToken);
                continue;
            }

            if (ShouldRetry(response.StatusCode) && attempt < attempts)
            {
                _logger.LogWarning(
                    "WH {Operation} returned HTTP {StatusCode} after {ElapsedMs}ms on attempt {Attempt}/{Attempts}. Retrying...",
                    operationName,
                    (int)response.StatusCode,
                    GetElapsedMilliseconds(startedTick),
                    attempt,
                    attempts);
                response.Dispose();
                await DelayBeforeRetryAsync(cancellationToken);
                continue;
            }

            if (!response.IsSuccessStatusCode)
            {
                var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
                response.Dispose();
                throw new InvalidOperationException(
                    $"{sourceName} returned {(int)response.StatusCode}: {responseBody}");
            }

            _logger.LogInformation(
                "WH {Operation} completed with HTTP {StatusCode} in {ElapsedMs}ms on attempt {Attempt}/{Attempts}.",
                operationName,
                (int)response.StatusCode,
                GetElapsedMilliseconds(startedTick),
                attempt,
                attempts);
            return response;
        }

        throw new InvalidOperationException($"{sourceName} request failed: {lastException?.Message ?? "Unknown error"}");
    }

    private async Task<HttpResponseMessage> SendPostWithRetryAsync(
        string endpoint,
        object requestBody,
        string operationName,
        string sourceName,
        CancellationToken cancellationToken,
        string? idempotencyKey = null)
    {
        var attempts = Math.Max(1, _options.MaxRetryAttempts + 1);
        Exception? lastException = null;

        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            HttpResponseMessage response;
            var startedAt = DateTime.UtcNow;
            var startedTick = Environment.TickCount64;
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
                {
                    Content = JsonContent.Create(requestBody)
                };

                ForwardAuthorizationHeader(request);
                AddIdempotencyKey(request, idempotencyKey);
                _logger.LogInformation(
                    "WH {Operation} -> {Method} {Endpoint} attempt {Attempt}/{Attempts} started at {StartedAtUtc}",
                    operationName,
                    "POST",
                    endpoint,
                    attempt,
                    attempts,
                    startedAt);
                response = await _httpClient.SendAsync(request, cancellationToken);
            }
            catch (Exception ex)
            {
                lastException = ex;
                _logger.LogWarning(
                    ex,
                    "WH {Operation} failed before response after {ElapsedMs}ms on attempt {Attempt}/{Attempts}.",
                    operationName,
                    GetElapsedMilliseconds(startedTick),
                    attempt,
                    attempts);
                if (attempt >= attempts)
                {
                    throw new InvalidOperationException($"{sourceName} request failed: {ex.Message}", ex);
                }

                await DelayBeforeRetryAsync(cancellationToken);
                continue;
            }

            if (ShouldRetry(response.StatusCode) && attempt < attempts)
            {
                _logger.LogWarning(
                    "WH {Operation} returned HTTP {StatusCode} after {ElapsedMs}ms on attempt {Attempt}/{Attempts}. Retrying...",
                    operationName,
                    (int)response.StatusCode,
                    GetElapsedMilliseconds(startedTick),
                    attempt,
                    attempts);
                response.Dispose();
                await DelayBeforeRetryAsync(cancellationToken);
                continue;
            }

            return response;
        }

        throw new InvalidOperationException($"{sourceName} request failed: {lastException?.Message ?? "Unknown error"}");
    }

    private static long GetElapsedMilliseconds(long startedTick)
    {
        return Environment.TickCount64 - startedTick;
    }

    private static bool ShouldRetry(System.Net.HttpStatusCode statusCode)
    {
        var code = (int)statusCode;
        return code == 408 || code == 425 || code == 429 || code >= 500;
    }

    private async Task DelayBeforeRetryAsync(CancellationToken cancellationToken)
    {
        var delayMs = Math.Max(0, _options.RetryDelayMilliseconds);
        if (delayMs > 0)
        {
            await Task.Delay(delayMs, cancellationToken);
        }
    }

    private void AddIdempotencyKey(HttpRequestMessage request, string? idempotencyKey)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return;
        }

        request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey.Trim());
    }

    private static string BuildRequestHash(object requestBody)
    {
        var json = JsonSerializer.Serialize(requestBody, JsonOptions);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(json));
        return Convert.ToHexString(bytes);
    }

    private static string BuildIdempotencyKey(string prefix, string value)
    {
        var safePrefix = string.IsNullOrWhiteSpace(prefix) ? "wh" : prefix.Trim();
        var safeValue = string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{safePrefix}:{safeValue}")));
        return $"{safePrefix}-{hash}";
    }

    private void ForwardAuthorizationHeader(HttpRequestMessage request, string? authorizationHeader = null)
    {
        var authorization = string.IsNullOrWhiteSpace(authorizationHeader)
            ? _httpContextAccessor.HttpContext?.Request.Headers.Authorization.ToString()
            : authorizationHeader;
        if (!string.IsNullOrWhiteSpace(authorization))
        {
            request.Headers.TryAddWithoutValidation("Authorization", authorization);
        }
    }

    private static string BuildResponseErrorDetails(HttpResponseMessage response, string responseBody)
    {
        var details = new List<string>
        {
            $"Status={(int)response.StatusCode}"
        };

        if (!string.IsNullOrWhiteSpace(response.ReasonPhrase))
        {
            details.Add($"Reason={response.ReasonPhrase}");
        }

        if (response.Headers.WwwAuthenticate.Any())
        {
            details.Add($"WWW-Authenticate={string.Join(";", response.Headers.WwwAuthenticate.Select(x => x.ToString()))}");
        }

        if (response.Headers.RetryAfter != null)
        {
            details.Add($"Retry-After={response.Headers.RetryAfter}");
        }

        if (response.Headers.TryGetValues("x-request-id", out var requestIds))
        {
            details.Add($"x-request-id={string.Join(";", requestIds)}");
        }

        if (string.IsNullOrWhiteSpace(responseBody))
        {
            details.Add("Body=<empty>");
        }
        else
        {
            details.Add($"Body={responseBody}");
        }

        return string.Join(" | ", details);
    }

    private static string? ParseWarehouseMessage(string? responseBody)
    {
        if (string.IsNullOrWhiteSpace(responseBody))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(responseBody);
            var root = document.RootElement;

            if (root.ValueKind == JsonValueKind.String)
            {
                return root.GetString()?.Trim();
            }

            if (root.ValueKind == JsonValueKind.Object &&
                root.TryGetProperty("message", out var messageProperty) &&
                messageProperty.ValueKind == JsonValueKind.String)
            {
                return messageProperty.GetString()?.Trim();
            }
        }
        catch
        {
            return null;
        }

        return null;
    }

    private static bool? ParseWarehouseSuccess(string? responseBody)
    {
        if (string.IsNullOrWhiteSpace(responseBody))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(responseBody);
            var root = document.RootElement;

            if (root.ValueKind == JsonValueKind.Object &&
                root.TryGetProperty("success", out var successProperty))
            {
                return successProperty.ValueKind switch
                {
                    JsonValueKind.True => true,
                    JsonValueKind.False => false,
                    JsonValueKind.String when bool.TryParse(successProperty.GetString(), out var parsed) => parsed,
                    _ => null
                };
            }
        }
        catch
        {
            return null;
        }

        return null;
    }
}
