// 取代馬偕內部私有 NuGet 套件 MchHttpService（原 8.0.0）的本地實作。
// 只實作 HsnService 實際用到的成員，命名空間與方法簽章與原套件一致，
// 讓 Services/Hsn/HsnService.cs 不需要調整呼叫方式。
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MchHttpService;

public abstract class HttpBaseService(IHttpClientFactory httpClientFactory, ILogger? logger = null)
{
    /// <summary>
    /// 後端可能回 camelCase 或 PascalCase，統一以不分大小寫比對。
    /// 另外放寬兩種最常見的型別漂移，避免單一欄位型別不符就讓整包回應解析失敗：
    ///   - AllowReadingFromString：JSON 字串 "22" 可讀進 int/decimal 等數值屬性
    ///   - TolerantStringConverter：JSON 數字 22 或布林可讀進 string 屬性
    /// 這兩種在本專案實際發生過（LOG_ID 是 int 但前端宣告成 string），
    /// 而且失敗方式是整個 ResponseModel 變成 null，症狀看起來像「查無資料」，極難追查。
    /// </summary>
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Converters = { new TolerantStringConverter() }
    };

    protected IHttpClientFactory HttpClientFactory { get; } = httpClientFactory;

    /// <summary>可為 null：未注入時只是少了診斷訊息，不影響行為。</summary>
    private readonly ILogger? _logger = logger;

    protected Task<TResult?> HttpGetDataAsync<TResult>(string url, Dictionary<string, string>? headers = null)
        => SendAsync<TResult>(HttpMethod.Get, url, headers, null, null);

    protected Task<TResult?> HttpPostDataAsync<TResult>(string url, Dictionary<string, string>? headers, string contentType, string body)
        => SendAsync<TResult>(HttpMethod.Post, url, headers, contentType, body);

    protected Task<TResult?> HttpPutDataAsync<TResult>(string url, Dictionary<string, string>? headers, string contentType, string body)
        => SendAsync<TResult>(HttpMethod.Put, url, headers, contentType, body);

    protected Task<TResult?> HttpDeleteDataAsync<TResult>(string url, Dictionary<string, string>? headers = null)
        => SendAsync<TResult>(HttpMethod.Delete, url, headers, null, null);

    private async Task<TResult?> SendAsync<TResult>(
        HttpMethod method,
        string url,
        Dictionary<string, string>? headers,
        string? contentType,
        string? body)
    {
        using var request = new HttpRequestMessage(method, url);

        if (headers is not null)
        {
            foreach (var header in headers)
                request.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        if (body is not null)
            request.Content = new StringContent(body, Encoding.UTF8, contentType ?? "application/json");

        using var client = HttpClientFactory.CreateClient();
        var route = request.RequestUri?.IsAbsoluteUri is true ? request.RequestUri.AbsolutePath : "(relative)";

        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request);
        }
        catch (Exception ex)
        {
            _logger?.LogWarning("HTTP 呼叫失敗 {Method} {Route} {ExceptionType}", method, route, ex.GetType().Name);
            throw;
        }

        using (response)
        {
            // 後端即使回非 2xx 也會帶 ResponseModel 內容，因此一律嘗試解析
            var json = await response.Content.ReadAsStringAsync();

            if (string.IsNullOrWhiteSpace(json))
            {
                if (!response.IsSuccessStatusCode)
                    _logger?.LogWarning("HTTP {Status} 且無回應內容 {Method} {Route}",
                        (int)response.StatusCode, method, route);
                return default;
            }

            try
            {
                return JsonSerializer.Deserialize<TResult>(json, JsonOptions);
            }
            catch (JsonException ex)
            {
                _logger?.LogWarning(
                    "回應解析失敗 {Method} {Route} HTTP {Status} 目標型別 {Type} 位元組位置 {Position}",
                    method, route, (int)response.StatusCode, typeof(TResult).Name, ex.BytePositionInLine);
                return default;
            }
        }
    }

    /// <summary>
    /// 把 JSON 的數字／布林也接受成 string，避免後端欄位型別與前端宣告不一致時整包解析失敗。
    /// 一併覆寫 property name 的讀寫，否則 Dictionary&lt;string, T&gt; 的鍵會因為找不到
    /// 對應實作而丟 NotSupportedException。
    /// </summary>
    private sealed class TolerantStringConverter : JsonConverter<string?>
    {
        public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            => reader.TokenType switch
            {
                JsonTokenType.String => reader.GetString(),
                JsonTokenType.Number => reader.TryGetInt64(out var l)
                    ? l.ToString(CultureInfo.InvariantCulture)
                    : reader.GetDouble().ToString(CultureInfo.InvariantCulture),
                JsonTokenType.True => "true",
                JsonTokenType.False => "false",
                JsonTokenType.Null => null,
                _ => throw new JsonException($"無法將 {reader.TokenType} 轉換為字串")
            };

        public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options)
        {
            if (value is null) writer.WriteNullValue();
            else writer.WriteStringValue(value);
        }

        public override string ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            => reader.GetString() ?? string.Empty;

        public override void WriteAsPropertyName(Utf8JsonWriter writer, string? value, JsonSerializerOptions options)
            => writer.WritePropertyName(value ?? string.Empty);
    }

    /// <summary>把 DTO 的公開屬性攤平成 query string，null 值略過。</summary>
    protected static string BuildQueryString<TModel>(TModel requestDto)
    {
        if (requestDto is null)
            return string.Empty;

        var pairs = requestDto.GetType()
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead)
            .Select(p => new { p.Name, Value = p.GetValue(requestDto) })
            .Where(p => p.Value is not null)
            .Select(p => $"{Uri.EscapeDataString(p.Name)}={Uri.EscapeDataString(FormatValue(p.Value!))}");

        return string.Join("&", pairs);
    }

    private static string FormatValue(object value) => value switch
    {
        DateTime dt => dt.ToString("yyyy-MM-ddTHH:mm:ss"),
        bool b => b ? "true" : "false",
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty
    };
}
