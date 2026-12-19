using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace PhoHuyenWeb.Services;

public sealed class MoMoPaymentService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;

    public MoMoPaymentService(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
    }

    private string? GetSetting(string envKey, string configKey)
    {
        var envVal = Environment.GetEnvironmentVariable(envKey);
        if (!string.IsNullOrWhiteSpace(envVal))
            return envVal.Trim();

        var cfgVal = _configuration[configKey];
        return string.IsNullOrWhiteSpace(cfgVal) ? null : cfgVal.Trim();
    }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(GetSetting("MOMO_PARTNER_CODE", "MoMo:PartnerCode")) &&
        !string.IsNullOrWhiteSpace(GetSetting("MOMO_ACCESS_KEY", "MoMo:AccessKey")) &&
        !string.IsNullOrWhiteSpace(GetSetting("MOMO_SECRET_KEY", "MoMo:SecretKey"));

    public async Task<MoMoCreateResult> CreatePaymentAsync(
        IReadOnlyList<string> orderIds,
        long amount,
        string orderInfo)
    {
        var partnerCode = GetSetting("MOMO_PARTNER_CODE", "MoMo:PartnerCode");
        var accessKey = GetSetting("MOMO_ACCESS_KEY", "MoMo:AccessKey");
        var secretKey = GetSetting("MOMO_SECRET_KEY", "MoMo:SecretKey");

        if (string.IsNullOrWhiteSpace(partnerCode) ||
            string.IsNullOrWhiteSpace(accessKey) ||
            string.IsNullOrWhiteSpace(secretKey))
        {
            return new MoMoCreateResult
            {
                Success = false,
                Message = "Chưa cấu hình MOMO_PARTNER_CODE, MOMO_ACCESS_KEY, MOMO_SECRET_KEY trong file .env."
            };
        }

        var endpoint = GetSetting("MOMO_ENDPOINT", "MoMo:Endpoint")
            ?? "https://test-payment.momo.vn/v2/gateway/api/create";
        var redirectUrl = GetSetting("MOMO_REDIRECT_URL", "MoMo:RedirectUrl")
            ?? "http://localhost:3000/customer/payment/momo-return";
        var ipnUrl = GetSetting("MOMO_IPN_URL", "MoMo:IpnUrl")
            ?? "http://localhost:5273/api/payments/momo/ipn";
        var requestType = GetSetting("MOMO_REQUEST_TYPE", "MoMo:RequestType")
            ?? "captureWallet";

        var momoOrderId = orderIds.Count == 1
            ? orderIds[0]
            : $"BATCH-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";
        var requestId = $"REQ-{Guid.NewGuid():N}"[..20];
        var extraDataJson = JsonSerializer.Serialize(new { orderIds });
        var extraData = Convert.ToBase64String(Encoding.UTF8.GetBytes(extraDataJson));

        var rawSignature =
            $"accessKey={accessKey}" +
            $"&amount={amount}" +
            $"&extraData={extraData}" +
            $"&ipnUrl={ipnUrl}" +
            $"&orderId={momoOrderId}" +
            $"&orderInfo={orderInfo}" +
            $"&partnerCode={partnerCode}" +
            $"&redirectUrl={redirectUrl}" +
            $"&requestId={requestId}" +
            $"&requestType={requestType}";

        var signature = ComputeHmacSha256(rawSignature, secretKey);

        var payload = new
        {
            partnerCode,
            partnerName = "Pho Huyen",
            storeId = "PhoHuyenStore",
            requestId,
            amount,
            orderId = momoOrderId,
            orderInfo,
            redirectUrl,
            ipnUrl,
            lang = "vi",
            extraData,
            requestType,
            signature
        };

        var client = _httpClientFactory.CreateClient();
        var response = await client.PostAsJsonAsync(endpoint, payload);
        var responseBody = await response.Content.ReadAsStringAsync();

        using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(responseBody) ? "{}" : responseBody);
        var root = doc.RootElement;
        var resultCode = root.TryGetProperty("resultCode", out var rcProp) ? rcProp.GetInt32() : -1;
        var payUrl = root.TryGetProperty("payUrl", out var urlProp) ? urlProp.GetString() : null;
        var message = root.TryGetProperty("message", out var msgProp) ? msgProp.GetString() : null;

        return new MoMoCreateResult
        {
            Success = response.IsSuccessStatusCode && resultCode == 0 && !string.IsNullOrWhiteSpace(payUrl),
            Mode = "momo",
            PayUrl = payUrl,
            MoMoOrderId = momoOrderId,
            RequestId = requestId,
            ResultCode = resultCode,
            Message = message ?? "Không thể khởi tạo giao dịch MoMo."
        };
    }

    public bool VerifyCallbackSignature(
        string? partnerCode,
        string? orderId,
        string? requestId,
        long amount,
        string? orderInfo,
        string? orderType,
        long transId,
        int resultCode,
        string? message,
        string? payType,
        long responseTime,
        string? extraData,
        string? signature)
    {
        var accessKey = GetSetting("MOMO_ACCESS_KEY", "MoMo:AccessKey");
        var secretKey = GetSetting("MOMO_SECRET_KEY", "MoMo:SecretKey");

        if (string.IsNullOrWhiteSpace(accessKey) ||
            string.IsNullOrWhiteSpace(secretKey) ||
            string.IsNullOrWhiteSpace(signature))
        {
            return false;
        }

        var rawSignature =
            $"accessKey={accessKey}" +
            $"&amount={amount}" +
            $"&extraData={extraData ?? string.Empty}" +
            $"&message={message ?? string.Empty}" +
            $"&orderId={orderId ?? string.Empty}" +
            $"&orderInfo={orderInfo ?? string.Empty}" +
            $"&orderType={orderType ?? string.Empty}" +
            $"&partnerCode={partnerCode ?? string.Empty}" +
            $"&payType={payType ?? string.Empty}" +
            $"&requestId={requestId ?? string.Empty}" +
            $"&responseTime={responseTime}" +
            $"&resultCode={resultCode}" +
            $"&transId={transId}";

        var expected = ComputeHmacSha256(rawSignature, secretKey);
        return string.Equals(expected, signature, StringComparison.OrdinalIgnoreCase);
    }

    public static IReadOnlyList<string> ExtractOrderIds(string? orderId, string? extraData)
    {
        if (!string.IsNullOrWhiteSpace(extraData))
        {
            try
            {
                var json = Encoding.UTF8.GetString(Convert.FromBase64String(extraData));
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("orderIds", out var arr) &&
                    arr.ValueKind == JsonValueKind.Array)
                {
                    var ids = arr.EnumerateArray()
                        .Where(x => x.ValueKind == JsonValueKind.String)
                        .Select(x => x.GetString()!)
                        .Where(x => !string.IsNullOrWhiteSpace(x))
                        .ToList();
                    if (ids.Count > 0)
                        return ids;
                }
            }
            catch
            {
                // Fallback to orderId
            }
        }

        return string.IsNullOrWhiteSpace(orderId) ? [] : [orderId];
    }

    private static string ComputeHmacSha256(string rawData, string secretKey)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secretKey));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(rawData));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}

public sealed class MoMoCreateResult
{
    public bool Success { get; init; }
    public string Mode { get; init; } = "momo";
    public string? PayUrl { get; init; }
    public string MoMoOrderId { get; init; } = string.Empty;
    public string RequestId { get; init; } = string.Empty;
    public int ResultCode { get; init; }
    public string? Message { get; init; }
}
