using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text;
using Microsoft.Extensions.Options;
using OrderApi.Dtos;
using OrderApi.Models;
using OrderApi.Services.Common;
using OrderApi.Services.External.Tms;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class TmsDeliveryOrderClient : ITmsDispatchClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;
    private readonly TmsDeliveryApiOptions _options;
    private readonly ILogger<TmsDeliveryOrderClient> _logger;

    public TmsDeliveryOrderClient(
        HttpClient httpClient,
        IOptions<TmsDeliveryApiOptions> options,
        ILogger<TmsDeliveryOrderClient> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<ServiceResult<TmsDispatchSyncResponseDto>> CreatePreparingDispatchAsync(
        Order order,
        IReadOnlyDictionary<int, string>? pickupLocationsByOrderItemId = null,
        CancellationToken cancellationToken = default)
    {
        return await CreatePreparingDispatchAsync(
            TmsDispatchPayloadFactory.CreateDeliveryOrder(order),
            order.OrderNo,
            cancellationToken);
    }

    public async Task<ServiceResult<TmsDispatchSyncResponseDto>> CreatePreparingDispatchAsync(
        OrderSubOrder subOrder,
        CancellationToken cancellationToken = default)
    {
        return await CreatePreparingDispatchAsync(
            TmsDispatchPayloadFactory.CreateDeliveryOrder(subOrder),
            subOrder.SubOrderNo,
            cancellationToken);
    }

    private async Task<ServiceResult<TmsDispatchSyncResponseDto>> CreatePreparingDispatchAsync(
        TmsDeliveryOrderPayloadDto payload,
        string referenceNo,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.BaseUrl))
        {
            return new ServiceResult<TmsDispatchSyncResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "TmsDeliveryApi:BaseUrl is not configured.");
        }

        if (string.IsNullOrWhiteSpace(_options.DeliveryOrdersEndpoint))
        {
            return new ServiceResult<TmsDispatchSyncResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "TmsDeliveryApi:DeliveryOrdersEndpoint is not configured.");
        }

        if (payload.Items.Count == 0)
        {
            return new ServiceResult<TmsDispatchSyncResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "TMS delivery order requires at least one prepared lot.");
        }

        try
        {
            var payloadJson = JsonSerializer.Serialize(payload, JsonOptions);
            var idempotencyKey = BuildIdempotencyKey(referenceNo, payloadJson);
            using var request = new HttpRequestMessage(HttpMethod.Post, _options.DeliveryOrdersEndpoint)
            {
                Content = new StringContent(payloadJson, Encoding.UTF8, "application/json")
            };
            request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
            ApplyAuthorizationHeader(request);

            _logger.LogInformation(
                "TMS CreateDeliveryOrder -> POST {Endpoint} Ref={ReferenceNo} Items={ItemCount} Payload={Payload}",
                _options.DeliveryOrdersEndpoint,
                referenceNo,
                payload.Items.Count,
                payloadJson);

            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

            _logger.LogInformation(
                "TMS CreateDeliveryOrder <- HTTP {StatusCode} Ref={ReferenceNo} RawResponse={ResponseBody}",
                (int)response.StatusCode,
                referenceNo,
                responseBody);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "TMS CreateDeliveryOrder returned HTTP {StatusCode}. Ref={ReferenceNo} Response={Response}",
                    (int)response.StatusCode,
                    referenceNo,
                    responseBody);
                return new ServiceResult<TmsDispatchSyncResponseDto>(
                    ServiceResultType.ValidationError,
                    ErrorMessage: $"TMS delivery orders API returned {(int)response.StatusCode}: {responseBody}. Request payload: {payloadJson}");
            }

            var (deliveryOrderResponse, parseMode) = TryReadDeliveryOrderResponse(responseBody);
            var dispatchRef = deliveryOrderResponse?.Order?.OrderRef?.Trim()
                ?? TryReadDispatchRef(responseBody)
                ?? referenceNo.Trim();
            var responseItems = deliveryOrderResponse?.Order?.Items
                .Where(x => !string.IsNullOrWhiteSpace(x.ItemId))
                .Select(x => new TmsDispatchItemSyncResponseDto
                {
                    ItemId = x.ItemId.Trim(),
                    Status = x.Status.Trim(),
                    TripId = string.IsNullOrWhiteSpace(x.TripId) ? null : x.TripId.Trim(),
                    AttemptNumber = x.AttemptNumber,
                    DroppedOffAt = x.DroppedOffAt,
                    PodScannedAt = x.PodScannedAt,
                    PodScannedBy = string.IsNullOrWhiteSpace(x.PodScannedBy) ? null : x.PodScannedBy.Trim(),
                    PodMethod = string.IsNullOrWhiteSpace(x.PodMethod) ? null : x.PodMethod.Trim()
                })
                .ToList() ?? new List<TmsDispatchItemSyncResponseDto>();

            _logger.LogInformation(
                "TMS CreateDeliveryOrder parsed response. Ref={ReferenceNo} ParseMode={ParseMode} DispatchRef={DispatchRef} OrderStatus={OrderStatus} ParsedItemCount={ItemCount} Warnings={Warnings}",
                referenceNo,
                parseMode,
                dispatchRef,
                deliveryOrderResponse?.Order?.OrderStatus,
                responseItems.Count,
                deliveryOrderResponse?.Warnings != null ? string.Join(" | ", deliveryOrderResponse.Warnings) : string.Empty);

            if (responseItems.Count == 0 && payload.Items.Count > 0)
            {
                _logger.LogWarning(
                    "TMS CreateDeliveryOrder response had no item statuses. Ref={ReferenceNo} ParseMode={ParseMode} PayloadItemCount={PayloadItemCount}. Falling back to request items so OMS can continue. RawResponse={ResponseBody}",
                    referenceNo,
                    parseMode,
                    payload.Items.Count,
                    responseBody);

                responseItems = payload.Items
                    .Where(x => !string.IsNullOrWhiteSpace(x.ItemId))
                    .Select(x => new TmsDispatchItemSyncResponseDto
                    {
                        ItemId = x.ItemId.Trim(),
                        Status = "PENDING"
                    })
                    .ToList();
            }

            return new ServiceResult<TmsDispatchSyncResponseDto>(
                ServiceResultType.Success,
                new TmsDispatchSyncResponseDto
                {
                    DispatchRef = dispatchRef,
                    TmsOrderId = deliveryOrderResponse?.Order?.Id?.Trim(),
                    OrderStatus = deliveryOrderResponse?.Order?.OrderStatus?.Trim(),
                    SyncStatus = "Succeeded",
                    SyncedAt = DateTime.UtcNow,
                    Message = string.IsNullOrWhiteSpace(responseBody) ? "Created delivery order in TMS." : responseBody,
                    Items = responseItems,
                    Warnings = deliveryOrderResponse?.Warnings ?? new List<string>()
                });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "TMS CreateDeliveryOrder request failed for Ref={ReferenceNo}.", referenceNo);
            return new ServiceResult<TmsDispatchSyncResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: $"TMS delivery orders API request failed: {ex.Message}");
        }
    }

    public Task<ServiceResult<TmsDispatchSyncResponseDto>> UpdatePreparingDispatchAsync(
        Order order,
        IReadOnlyDictionary<int, string>? pickupLocationsByOrderItemId = null,
        CancellationToken cancellationToken = default)
    {
        return CreatePreparingDispatchAsync(order, pickupLocationsByOrderItemId, cancellationToken);
    }

    public Task<ServiceResult<TmsDispatchSyncResponseDto>> UpdatePreparingDispatchAsync(
        OrderSubOrder subOrder,
        CancellationToken cancellationToken = default)
    {
        return CreatePreparingDispatchAsync(subOrder, cancellationToken);
    }

    private static string BuildIdempotencyKey(string referenceNo, string payloadJson)
    {
        var normalizedReferenceNo = string.IsNullOrWhiteSpace(referenceNo)
            ? "unknown"
            : referenceNo.Trim();

        using var sha256 = SHA256.Create();
        var hashBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(payloadJson));
        var hash = Convert.ToHexString(hashBytes)[..16].ToLowerInvariant();
        return $"oms-delivery-order-{normalizedReferenceNo}-{hash}";
    }

    private void ApplyAuthorizationHeader(HttpRequestMessage request)
    {
        if (string.IsNullOrWhiteSpace(_options.AuthorizationToken))
        {
            return;
        }

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.AuthorizationToken.Trim());
    }

    private static string? TryReadDispatchRef(string responseBody)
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

            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            foreach (var name in new[] { "dispatchRef", "deliveryOrderNo", "orderNo", "orderRef", "id" })
            {
                if (!root.TryGetProperty(name, out var property))
                {
                    continue;
                }

                var value = property.ValueKind == JsonValueKind.String
                    ? property.GetString()
                    : property.ValueKind == JsonValueKind.Number
                        ? property.GetRawText()
                        : null;

                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value.Trim();
                }
            }
        }
        catch
        {
            return null;
        }

        return null;
    }

    private static (TmsCreateDeliveryOrderResponseDto? Response, string ParseMode) TryReadDeliveryOrderResponse(string responseBody)
    {
        if (string.IsNullOrWhiteSpace(responseBody))
        {
            return (null, "empty");
        }

        try
        {
            var wrappedResponse = JsonSerializer.Deserialize<TmsCreateDeliveryOrderResponseDto>(responseBody, JsonOptions);
            if (wrappedResponse?.Order != null)
            {
                return (wrappedResponse, "wrapped");
            }

            var rootResponse = JsonSerializer.Deserialize<TmsCreateDeliveryOrderRootResponseDto>(responseBody, JsonOptions);
            if (rootResponse == null)
            {
                return (null, "unparsed");
            }

            return (new TmsCreateDeliveryOrderResponseDto
            {
                Order = rootResponse,
                Warnings = rootResponse.Warnings
            }, "root");
        }
        catch
        {
            return (null, "failed");
        }
    }
}
