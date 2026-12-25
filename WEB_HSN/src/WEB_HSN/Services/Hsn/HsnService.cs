using MchHttpService;
using ResponseModel;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using WEB_HSN.Config;
using WEB_HSN.Dtos.Hsn;
using WEB_HSN.Enums;
using WEB_HSN.Interfaces.Hsn;
using WEB_HSN.Models.Common;
using HSN.FoodSafety;
using HSN.Leftovers;
using Microsoft.AspNetCore.Components.Authorization;
using System.Security.Claims;
using static ResponseModel.ResponseMapper;

namespace WEB_HSN.Services.Hsn;

public class HsnService(IHttpClientFactory httpClient, ILogger<HsnService> logger, IServiceProvider services)
    // logger 一併交給基底類別：回應解析失敗的細節（URL／型別／原始 JSON）在那裡才記得到
    : HttpBaseService(httpClient, logger), IHsnService
{
    /// <summary>影像辨識專用的 HttpClient 名稱；逾時遠長於 HttpClient 預設的 100 秒。</summary>
    public const string GpuHttpClientName = "gpu-recognize";

    /// <summary>
    /// 設 360 秒而不是 100 秒：GPU 推論實測 46～118 秒，冷啟動更久。
    /// 比 DDM 對 GPU 的 300 秒長，讓內層先逾時並回明確錯誤，而不是被外層掐斷連線。
    /// </summary>
    public static readonly TimeSpan GpuHttpClientTimeout = TimeSpan.FromSeconds(360);

    private readonly IHttpClientFactory _httpClientFactory = httpClient;
    private readonly ILogger<HsnService> _logger = logger;
    private readonly IServiceProvider _services = services;

    private RequestAuthInfo? _resolvedAuth;
    private bool _authResolved;

    public RequestAuthInfo? AuthInfo { get; set; }

    public void SetRequestAuthInfo(RequestAuthInfo authInfo)
    {
        AuthInfo = authInfo;
    }

    /// <summary>
    /// 組出下游 API 需要的標頭。呼叫端若沒有先 SetRequestAuthInfo，
    /// 會自動從目前的登入狀態解析，避免頁面漏設而被 DDM 擋成 401。
    /// </summary>
    private async Task<Dictionary<string, string>?> GetAuthHeadersAsync()
    {
        var info = AuthInfo ?? await ResolveAuthFromStateAsync();
        if (info == null) return null;

        var headers = new Dictionary<string, string>();
        // DDM 的 hsn / user 端點皆為 RequireAuthorization，必須帶 JWT
        if (!string.IsNullOrEmpty(info.AccessToken))
            headers.Add("Authorization", $"Bearer {info.AccessToken}");
        if (!string.IsNullOrEmpty(info.RequestUserId))
            headers.Add("X-User-Id", info.RequestUserId);
        if (!string.IsNullOrEmpty(info.RequestUserName))
            headers.Add("X-User-Name", Uri.EscapeDataString(info.RequestUserName!));
        if (!string.IsNullOrEmpty(info.RequestUserEmployeeId))
            headers.Add("X-Employee-Id", info.RequestUserEmployeeId);
        if (!string.IsNullOrEmpty(info.RequestClientIp))
            headers.Add("X-Client-Ip", info.RequestClientIp);
        if (info.RequestUserRoles?.Any() == true)
            headers.Add("X-User-Roles", string.Join(",", info.RequestUserRoles));
        return headers;
    }

    private async Task<RequestAuthInfo?> ResolveAuthFromStateAsync()
    {
        if (_authResolved) return _resolvedAuth;
        _authResolved = true;

        // 登入端點等純 HTTP 情境下不存在 AuthenticationStateProvider，取不到就維持 null
        var provider = _services.GetService<AuthenticationStateProvider>();
        if (provider == null) return null;

        try
        {
            var user = (await provider.GetAuthenticationStateAsync()).User;
            if (user.Identity?.IsAuthenticated != true) return null;

            _resolvedAuth = new RequestAuthInfo
            {
                RequestUserId = user.FindFirst("preferred_username")?.Value
                                ?? user.FindFirst(ClaimTypes.NameIdentifier)?.Value,
                RequestUserName = user.FindFirst(ClaimTypes.GivenName)?.Value,
                RequestUserEmployeeId = user.FindFirst("employeeId")?.Value,
                AccessToken = user.FindFirst(RequestAuthInfo.AccessTokenClaimType)?.Value,
                RequestUserRoles = user.Claims.Where(c => c.Type == ClaimTypes.Role).Select(c => c.Value).ToList()
            };
        }
        catch (Exception ex)
        {
            _logger.LogInformation("[{Operate}] {Message}", OperateType.Query, $"解析登入狀態失敗: {ex.GetType().Name}");
        }

        return _resolvedAuth;
    }

    // ===== 帳號 =====

    public async Task<(LoginResultDto? result, string? error)> LoginAsync(string employeeId, string password)
    {
        try
        {
            string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.AuthGroupRoute}{HsnSvcConfig.LoginRoute}";
            var body = JsonSerializer.Serialize(new { username = employeeId, password });
            var result = await HttpPostDataAsync<AuthResponse<LoginResultDto>>(url, null, "application/json", body);

            if (result?.Status == 1 && result.Results?.Count > 0)
                return (result.Results[0], null);

            return (null, result?.Error ?? "帳號或密碼錯誤");
        }
        catch (Exception ex)
        {
            _logger.LogInformation("[{Operate}] {Message}", OperateType.Query, $"LoginAsync 發生例外: {ex.GetType().Name}");
            return (null, "登入服務無回應，請稍後再試");
        }
    }

    public async Task<(bool success, string? error)> RegisterAsync(string employeeId, string password, string? displayName)
    {
        try
        {
            string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.AuthGroupRoute}{HsnSvcConfig.RegisterRoute}";
            var body = JsonSerializer.Serialize(new { username = employeeId, password, displayName });
            var result = await HttpPostDataAsync<AuthResponse<AccountDto>>(url, null, "application/json", body);

            if (result?.Status == 1)
                return (true, null);

            return (false, result?.Error ?? "註冊失敗");
        }
        catch (Exception ex)
        {
            _logger.LogInformation("[{Operate}] {Message}", OperateType.Insert, $"RegisterAsync 發生例外: {ex.GetType().Name}");
            return (false, "註冊服務無回應，請稍後再試");
        }
    }

    private async Task<T?> PostQueryAsync<T>(string url, Dictionary<string, string?> parameters)
    {
        try
        {
            var qs = string.Join("&", parameters
                .Where(p => p.Value != null)
                .Select(p => $"{Uri.EscapeDataString(p.Key)}={Uri.EscapeDataString(p.Value!)}"));
            var fullUrl = string.IsNullOrEmpty(qs) ? url : $"{url}?{qs}";
            var result = await HttpPostDataAsync<ResponseModel<T>>(fullUrl, await GetAuthHeadersAsync(), "application/json", "");
            if (result?.IsSuccess() == true && result.Results?.Count > 0)
                return result.Results[0];
            return default;
        }
        catch (Exception ex)
        {
            _logger.LogInformation("[{Operate}] {Message}", OperateType.Query, $"API 呼叫失敗: {ex.GetType().Name}");
            return default;
        }
    }

    public async Task<UserProfileDto?> GetUserProfileAsync(string employeeId)
    {
        string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.GroupRoute}{HsnSvcConfig.GetUserProfileRoute}";
        return await PostQueryAsync<UserProfileDto>(url, new() { ["employeeId"] = employeeId });
    }

    public async Task<DashboardSummaryDto?> GetDashboardSummaryAsync(string employeeId, DateTime targetDate)
    {
        string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.GroupRoute}{HsnSvcConfig.GetDashboardSummaryRoute}";
        return await PostQueryAsync<DashboardSummaryDto>(url, new()
        {
            ["employeeId"] = employeeId,
            ["targetDate"] = targetDate.ToString("yyyy-MM-dd")
        });
    }

    public async Task<List<DietLogDetailDto>?> GetDietLogsAsync(string employeeId, DateTime targetDate,
        int? logId = null, bool includePhotos = true)
    {
        try
        {
            string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.GroupRoute}{HsnSvcConfig.GetDietLogsRoute}";
            var qs = $"?employeeId={Uri.EscapeDataString(employeeId)}&targetDate={targetDate:yyyy-MM-dd}";
            if (logId.HasValue) qs += $"&logId={logId.Value}";
            if (!includePhotos) qs += "&includePhotos=false";
            var result = await HttpPostDataAsync<ResponseModel<DietLogDetailDto>>(url + qs, await GetAuthHeadersAsync(), "application/json", "");
            if (result?.IsSuccess() == true)
                return result.Results;
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogInformation("[{Operate}] {Message}", OperateType.Query, $"GetDietLogsAsync 發生例外: {ex.GetType().Name}");
            return null;
        }
    }

    public async Task<bool> EstimateSavedMealAsync(int logId)
    {
        var url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.PhotoGroupRoute}/EstimateSavedMeal?logId={logId}";
        try
        {
            var result = await HttpPostDataAsync<ResponseModel<object>>(url, await GetAuthHeadersAsync(), "application/json", "");
            return result?.IsSuccess() == true;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Meal estimate unavailable");
            return false;
        }
    }

    public async Task<List<DietLogHistoryDto>?> GetDietLogHistoryAsync(string employeeId, int daysBack = 30)
    {
        try
        {
            string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.GroupRoute}{HsnSvcConfig.GetDietLogHistoryRoute}";
            var qs = $"?employeeId={Uri.EscapeDataString(employeeId)}&daysBack={daysBack}";
            var result = await HttpPostDataAsync<ResponseModel<DietLogHistoryDto>>(url + qs, await GetAuthHeadersAsync(), "application/json", "");
            if (result?.IsSuccess() == true)
                return result.Results;
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogInformation("[{Operate}] {Message}", OperateType.Query, $"GetDietLogHistoryAsync 發生例外: {ex.GetType().Name}");
            return null;
        }
    }

    public async Task<DailyFeedbackDto?> GetDailyFeedbackAsync(string employeeId, DateTime targetDate)
    {
        string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.GroupRoute}{HsnSvcConfig.GetDailyFeedbackRoute}";
        return await PostQueryAsync<DailyFeedbackDto>(url, new()
        {
            ["employeeId"] = employeeId,
            ["targetDate"] = targetDate.ToString("yyyy-MM-dd")
        });
    }

    public async Task<DailyAnalysisDto?> GetDailyAnalysisAsync(string employeeId, DateTime targetDate)
    {
        string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.GroupRoute}{HsnSvcConfig.GetDailyAnalysisRoute}";
        return await PostQueryAsync<DailyAnalysisDto>(url, new()
        {
            ["employeeId"] = employeeId,
            ["targetDate"] = targetDate.ToString("yyyy-MM-dd")
        });
    }

    public async Task EnsureUserExistsAsync(string employeeId, string? userName)
    {
        try
        {
            var profile = await GetUserProfileAsync(employeeId);
            if (profile != null) return;

            string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.UserGroupRoute}{HsnSvcConfig.CreateUserRoute}";
            var dto = new WEB_HSN.Dtos.Hsn.UserCreateDto { EmployeeId = employeeId, UserName = userName ?? employeeId };
            await HttpPostDataAsync<object>(url, await GetAuthHeadersAsync(), "application/json", System.Text.Json.JsonSerializer.Serialize(dto));
        }
        catch (Exception ex)
        {
            _logger.LogInformation("[{Operate}] {Message}", OperateType.Insert, $"EnsureUserExistsAsync 發生例外: {ex.GetType().Name}");
        }
    }

    public async Task<GpuRecognizeResultDto?> RecognizeFoodAsync(byte[] imageBytes, string fileName, string employeeId,
        string? mealType = null, DateTime? recordDate = null, bool includeNutrition = true,
        CancellationToken cancellationToken = default)
    {
        try
        {
            string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.PhotoGroupRoute}{HsnSvcConfig.RecognizeFoodRoute}";

            var qs = new List<string>
            {
                $"employeeId={Uri.EscapeDataString(employeeId)}",
                "autoSave=false"
            };
            if (!string.IsNullOrEmpty(mealType))
                qs.Add($"mealType={Uri.EscapeDataString(mealType)}");
            if (recordDate.HasValue)
                qs.Add($"recordDate={Uri.EscapeDataString(recordDate.Value.ToString("yyyy-MM-dd"))}");
            if (!includeNutrition) qs.Add("includeNutrition=false");
            url = $"{url}?{string.Join("&", qs)}";

            using var content = new MultipartFormDataContent();
            content.Add(ImageMultipartPolicy.CreateContent(imageBytes), "image", fileName);

            // 必須用具名 client：預設的 100 秒逾時比 GPU 推論還短
            var client = _httpClientFactory?.CreateClient(GpuHttpClientName)
                         ?? new HttpClient { Timeout = GpuHttpClientTimeout };
            var headers = await GetAuthHeadersAsync();
            if (headers != null)
                foreach (var h in headers)
                    client.DefaultRequestHeaders.TryAddWithoutValidation(h.Key, h.Value);

            using var response = await client.PostAsync(url, content, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var message = response.StatusCode switch
                {
                    System.Net.HttpStatusCode.UnprocessableEntity => "照片中找不到食物。請讓餐點入鏡後重新上傳。",
                    System.Net.HttpStatusCode.BadRequest => "請使用 12 MB 以內的 JPG、PNG 或 WebP 照片。",
                    System.Net.HttpStatusCode.UnsupportedMediaType => "照片檔案無法讀取，請重新拍攝或另存為 JPG 後再上傳。",
                    System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden => "登入狀態已失效，請重新登入後上傳。",
                    System.Net.HttpStatusCode.TooManyRequests => "辨識服務目前忙碌，請稍後重試。",
                    System.Net.HttpStatusCode.ServiceUnavailable => "辨識服務暫時無法使用，請稍後重試。",
                    System.Net.HttpStatusCode.GatewayTimeout => "辨識等待逾時，請稍後重試。",
                    _ => "暫時無法辨識這張照片，請重試。"
                };
                return new() { UserMessage = message, UnreadableImage = response.StatusCode == System.Net.HttpStatusCode.UnsupportedMediaType };
            }
            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            var result = JsonSerializer.Deserialize<GpuRecognizeResultDto>(json, options);

            if (result?.Status != 1)
            {
                _logger.LogWarning("食物辨識回應非成功狀態｜HTTP {Status}",
                    (int)response.StatusCode);
                return null;
            }
            return result;
        }
        // 逾時與其他例外分開記：兩者的處理方式完全不同（前者要調逾時或看 GPU 負載，
        // 後者多半是程式或網路問題），混在一起會像今天一樣被誤判成辨識失敗。
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("食物辨識等待逾時");
            return new() { UserMessage = "辨識等待逾時，請稍後重試。" };
        }
        catch (HttpRequestException)
        {
            _logger.LogWarning("食物辨識服務未連線");
            return new() { UserMessage = "辨識服務暫時無法使用，請稍後重試。" };
        }
        catch (Exception ex)
        {
            _logger.LogWarning("食物辨識過程發生 {ExceptionType}", ex.GetType().Name);
            return null;
        }
    }

    public async Task<(string? Error, MealSaveReceipt? Receipt)> SaveMealAsync(byte[] imageBytes, string fileName, string employeeId, string? mealType, DateTime? recordDate, string? gpuResultJson,
        decimal? foodWeight = null, string? mealName = null, string? ingredients = null, string? portion = null, string? notes = null, GpuNutritionDto? confirmedNutrition = null, Guid? submissionId = null)
    {
        const string retryMessage = "請再按一次儲存。";
        try
        {
            string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.PhotoGroupRoute}{HsnSvcConfig.SaveMealRoute}";

            var qs = new List<string> { $"employeeId={Uri.EscapeDataString(employeeId)}" };
            if (!string.IsNullOrEmpty(mealType))
                qs.Add($"mealType={Uri.EscapeDataString(mealType)}");
            if (recordDate.HasValue)
            {
                // 使用者選的是日期 (time=00:00:00)，補上當下的時、分、秒，讓 RecordTime 反映實際儲存時刻
                var dt = recordDate.Value.TimeOfDay == TimeSpan.Zero
                    ? recordDate.Value.Date.Add(DateTime.Now.TimeOfDay)
                    : recordDate.Value;
                qs.Add($"recordDate={Uri.EscapeDataString(dt.ToString("yyyy-MM-ddTHH:mm:ss"))}");
            }
            url = $"{url}?{string.Join("&", qs)}";

            using var content = new MultipartFormDataContent();
            content.Add(ImageMultipartPolicy.CreateContent(imageBytes), "image", fileName);
            if (submissionId is { } draft)
                content.Add(new StringContent(draft.ToString("D")), "submissionId");
            if (!string.IsNullOrEmpty(gpuResultJson))
                content.Add(new StringContent(gpuResultJson), "gpuResultJson");
            if (confirmedNutrition is not null)
                content.Add(new StringContent(JsonSerializer.Serialize(confirmedNutrition)), "confirmedNutrition");
            if (foodWeight.HasValue)
                content.Add(new StringContent(foodWeight.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)), "foodWeight");
            else if (confirmedNutrition is not null)
                content.Add(new StringContent(""), "foodWeight");
            if (!string.IsNullOrEmpty(mealName))
                content.Add(new StringContent(mealName), "mealName");
            if (ingredients is not null)
                content.Add(new StringContent(ingredients), "ingredients");
            if (!string.IsNullOrEmpty(portion))
                content.Add(new StringContent(portion), "portion");
            if (!string.IsNullOrEmpty(notes))
                content.Add(new StringContent(notes), "notes");

            using var client = _httpClientFactory.CreateClient();
            var headers = await GetAuthHeadersAsync();
            if (headers != null)
                foreach (var h in headers)
                    client.DefaultRequestHeaders.TryAddWithoutValidation(h.Key, h.Value);

            using var response = await client.PostAsync(url, content);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Meal save returned HTTP {StatusCode}", (int)response.StatusCode);
                return response.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden
                    ? ("請重新登入。", null)
                    : (retryMessage, null);
            }

            var result = await response.Content.ReadFromJsonAsync<ResponseModel<MealSaveReceipt>>();
            if (result?.Status == ResponseStatus.Success && result.Results?.FirstOrDefault() is { LogId: > 0 } receipt)
                return (null, receipt);

            _logger.LogWarning("Meal save response has no saved log ID");
            return (retryMessage, null);
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Meal save failed with {ExceptionType}", ex.GetType().Name);
            return (retryMessage, null);
        }
    }

    public async Task<List<DiseaseCategoryDto>?> GetDiseaseCategoriesAsync()
    {
        try
        {
            string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.DiseaseGroupRoute}{HsnSvcConfig.GetDiseaseCategoriesRoute}";
            var result = await HttpPostDataAsync<ResponseModel<DiseaseCategoryDto>>(url, await GetAuthHeadersAsync(), "application/json", "");
            return result?.IsSuccess() == true ? result.Results : null;
        }
        catch (Exception ex)
        {
            _logger.LogInformation("[{Operate}] {Message}", OperateType.Query, $"GetDiseaseCategoriesAsync 發生例外: {ex.GetType().Name}");
            return null;
        }
    }

    public async Task<List<UserDiseaseDto>?> GetUserDiseasesAsync(string employeeId)
    {
        try
        {
            string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.DiseaseGroupRoute}{HsnSvcConfig.GetUserDiseasesRoute}";
            var result = await HttpPostDataAsync<ResponseModel<UserDiseaseDto>>(
                $"{url}?employeeId={Uri.EscapeDataString(employeeId)}", await GetAuthHeadersAsync(), "application/json", "");
            return result?.IsSuccess() == true ? result.Results : null;
        }
        catch (Exception ex)
        {
            _logger.LogInformation("[{Operate}] {Message}", OperateType.Query, $"GetUserDiseasesAsync 發生例外: {ex.GetType().Name}");
            return null;
        }
    }

    // 回傳後端的失敗原因（例如重複新增），讓畫面能顯示具體訊息而不是一律「新增失敗」
    public async Task<(bool Success, string? Error)> AddUserDiseaseAsync(string employeeId, int categoryId)
    {
        try
        {
            string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.DiseaseGroupRoute}{HsnSvcConfig.AddUserDiseaseRoute}";
            // 欄位名須與 DDM 的 UserDiseaseCreateDto 一致；送 DiseaseId 會讓 CategoryId 變成 0
            var dto = new { EmployeeId = employeeId, CategoryId = categoryId };
            var result = await HttpPostDataAsync<ResponseModel<object>>(
                url, await GetAuthHeadersAsync(), "application/json", System.Text.Json.JsonSerializer.Serialize(dto));

            if (result?.IsSuccess() == true) return (true, null);
            return (false, string.IsNullOrWhiteSpace(result?.Description) ? null : result.Description);
        }
        catch (Exception ex)
        {
            _logger.LogInformation("[{Operate}] {Message}", OperateType.Insert, $"AddUserDiseaseAsync 發生例外: {ex.GetType().Name}");
            return (false, null);
        }
    }

    // ===== 飲食禁忌與過敏原（呼叫方式與慢性病一致）=====

    public async Task<List<DietRestrictionCategoryDto>?> GetDietRestrictionCategoriesAsync()
    {
        try
        {
            string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.RestrictionGroupRoute}{HsnSvcConfig.GetRestrictionCategoriesRoute}";
            var result = await HttpPostDataAsync<ResponseModel<DietRestrictionCategoryDto>>(url, await GetAuthHeadersAsync(), "application/json", "");
            return result?.IsSuccess() == true ? result.Results : null;
        }
        catch (Exception ex)
        {
            _logger.LogInformation("[{Operate}] {Message}", OperateType.Query, $"GetDietRestrictionCategoriesAsync 發生例外: {ex.GetType().Name}");
            return null;
        }
    }

    public async Task<List<UserDietRestrictionDto>?> GetUserDietRestrictionsAsync(string employeeId)
    {
        try
        {
            string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.RestrictionGroupRoute}{HsnSvcConfig.GetUserRestrictionsRoute}";
            var result = await HttpPostDataAsync<ResponseModel<UserDietRestrictionDto>>(
                $"{url}?employeeId={Uri.EscapeDataString(employeeId)}", await GetAuthHeadersAsync(), "application/json", "");
            return result?.IsSuccess() == true ? result.Results : null;
        }
        catch (Exception ex)
        {
            _logger.LogInformation("[{Operate}] {Message}", OperateType.Query, $"GetUserDietRestrictionsAsync 發生例外: {ex.GetType().Name}");
            return null;
        }
    }

    public async Task<(bool Success, string? Error)> AddUserDietRestrictionAsync(string employeeId, int restrictionId)
    {
        try
        {
            string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.RestrictionGroupRoute}{HsnSvcConfig.AddUserRestrictionRoute}";
            var dto = new { EmployeeId = employeeId, RestrictionId = restrictionId };
            var result = await HttpPostDataAsync<ResponseModel<object>>(
                url, await GetAuthHeadersAsync(), "application/json", System.Text.Json.JsonSerializer.Serialize(dto));

            if (result?.IsSuccess() == true) return (true, null);
            return (false, string.IsNullOrWhiteSpace(result?.Description) ? null : result.Description);
        }
        catch (Exception ex)
        {
            _logger.LogInformation("[{Operate}] {Message}", OperateType.Insert, $"AddUserDietRestrictionAsync 發生例外: {ex.GetType().Name}");
            return (false, null);
        }
    }

    public async Task<bool> RemoveUserDietRestrictionAsync(string userRestrictionId)
    {
        try
        {
            string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.RestrictionGroupRoute}{HsnSvcConfig.RemoveUserRestrictionRoute}";
            // DDM 掛的是 MapDelete
            var result = await HttpDeleteDataAsync<ResponseModel<object>>(
                $"{url}?userRestrictionId={Uri.EscapeDataString(userRestrictionId)}", await GetAuthHeadersAsync());
            return result?.IsSuccess() == true;
        }
        catch (Exception ex)
        {
            _logger.LogInformation("[{Operate}] {Message}", OperateType.Delete, $"RemoveUserDietRestrictionAsync 發生例外: {ex.GetType().Name}");
            return false;
        }
    }

    public async Task<bool> RemoveUserDiseaseAsync(string userDiseaseId)
    {
        try
        {
            string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.DiseaseGroupRoute}{HsnSvcConfig.RemoveUserDiseaseRoute}";
            // DDM 掛的是 MapDelete，用 POST 會拿到 405
            var result = await HttpDeleteDataAsync<ResponseModel<object>>(
                $"{url}?userDiseaseId={Uri.EscapeDataString(userDiseaseId)}", await GetAuthHeadersAsync());
            return result?.IsSuccess() == true;
        }
        catch (Exception ex)
        {
            _logger.LogInformation("[{Operate}] {Message}", OperateType.Delete, $"RemoveUserDiseaseAsync 發生例外: {ex.GetType().Name}");
            return false;
        }
    }

    public async Task<bool> UpdateUserProfileAsync(string employeeId, string? gender, DateTime? birthday, string? experienceMode = null, string? medications = null)
    {
        try
        {
            string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.GroupRoute}{HsnSvcConfig.UpdateUserProfileRoute}";
            var dto = new { EmployeeId = employeeId, Gender = gender, Birthday = birthday, ExperienceMode = experienceMode, Medications = medications };
            var result = await HttpPostDataAsync<ResponseModel<object>>(
                url, await GetAuthHeadersAsync(), "application/json", System.Text.Json.JsonSerializer.Serialize(dto));
            return result?.IsSuccess() == true;
        }
        catch (Exception ex)
        {
            _logger.LogInformation("[{Operate}] {Message}", OperateType.Update, $"UpdateUserProfileAsync 發生例外: {ex.GetType().Name}");
            return false;
        }
    }

    // 一次寫入一整筆 HEALTH_METRICS。呼叫端要把當前值一併帶上，
    // 沒帶到的欄位在新的一筆裡會是 null，profile 讀最新一筆時就會看起來像被清空。
    public async Task<bool> RecordHealthMetricAsync(string employeeId, int? height, decimal? weight,
        decimal? bloodGlucose = null, string? bloodPressure = null,
        decimal? activityFactor = null, decimal? stressFactor = null)
    {
        try
        {
            string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.HealthGroupRoute}{HsnSvcConfig.RecordHealthMetricRoute}";
            // 欄位名須與 DDM 的 HealthMetricCreateDto 一致：
            // 送 UserWeight 會對不到 Weight，送員工編號給 UserId(int) 會反序列化失敗。
            var dto = new
            {
                EmployeeId = employeeId,
                Height = height,
                Weight = weight,
                BloodGlucose = bloodGlucose,
                BloodPressure = bloodPressure,
                ActivityFactor = activityFactor,
                StressFactor = stressFactor
            };
            var result = await HttpPostDataAsync<ResponseModel<object>>(
                url, await GetAuthHeadersAsync(), "application/json", System.Text.Json.JsonSerializer.Serialize(dto));
            return result?.IsSuccess() == true;
        }
        catch (Exception ex)
        {
            _logger.LogInformation("[{Operate}] {Message}", OperateType.Insert, $"RecordHealthMetricAsync 發生例外: {ex.GetType().Name}");
            return false;
        }
    }

    public async Task<bool> DeleteDietLogAsync(string logId)
    {
        try
        {
            string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.GroupRoute}{HsnSvcConfig.DeleteDietLogRoute}";
            // DDM 掛的是 MapDelete，用 POST 會拿到 405。
            // 同 UpdateDietLogAsync：results 是 [{"affectedRows":1}]，泛型不可用 bool。
            var result = await HttpDeleteDataAsync<ResponseModel<object>>(
                $"{url}?logId={Uri.EscapeDataString(logId)}", await GetAuthHeadersAsync());
            return result?.IsSuccess() == true;
        }
        catch (Exception ex)
        {
            _logger.LogInformation("[{Operate}] {Message}", OperateType.Delete, $"DeleteDietLogAsync 發生例外: {ex.GetType().Name}");
            return false;
        }
    }

    public async Task<bool> UpdateDietLogAsync(string logId, string? mealType, string? mealName, string? ingredients, string? portion = null, string? notes = null, MealNutritionCorrectionDto? nutrition = null)
    {
        try
        {
            string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.GroupRoute}{HsnSvcConfig.UpdateDietLogRoute}";
            var dto = new { LogId = logId, MealType = mealType, MealName = mealName, Ingredients = ingredients, Portion = portion, Notes = notes, Nutrition = nutrition };
            // DDM 掛的是 MapPut，用 POST 會拿到 405。
            // 泛型必須是 object 不能是 bool：後端回的 results 是 [{"affectedRows":1}]，
            // 物件轉不成 bool 會讓整包丟 JsonException，被攔下後一律變成「修改失敗」。
            var result = await HttpPutDataAsync<ResponseModel<object>>(
                url, await GetAuthHeadersAsync(), "application/json", System.Text.Json.JsonSerializer.Serialize(dto));
            return result?.IsSuccess() == true;
        }
        catch (Exception ex)
        {
            _logger.LogInformation("[{Operate}] {Message}", OperateType.Update, $"UpdateDietLogAsync 發生例外: {ex.GetType().Name}");
            return false;
        }
    }

    public async Task<LeftoverPreviewDto?> PreviewLeftoverAsync(byte[] imageBytes, string fileName, int logId,
        DateOnly recordDate, CancellationToken cancellationToken)
    {
        var url = FormattableString.Invariant(
            $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.PhotoGroupRoute}/PreviewLeftover?logId={logId}&recordDate={recordDate:yyyy-MM-dd}");
        try
        {
            using var client = _httpClientFactory.CreateClient(GpuHttpClientName);
            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            foreach (var header in await GetAuthHeadersAsync() ?? [])
                request.Headers.TryAddWithoutValidation(header.Key, header.Value);
            using var content = new MultipartFormDataContent();
            content.Add(ImageMultipartPolicy.CreateContent(imageBytes), "image", fileName);
            request.Content = content;
            using var response = await client.SendAsync(request, cancellationToken);
            return response.IsSuccessStatusCode
                ? await response.Content.ReadFromJsonAsync<LeftoverPreviewDto>(cancellationToken)
                : null;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogInformation("Leftover preview unavailable ({ErrorType})", ex.GetType().Name);
            return null;
        }
    }

    public async Task<bool> ApplyLeftoverAsync(
        byte[] imageBytes, string fileName,
        string logId, string previewTicket,
        decimal? leftoverCalories, decimal? leftoverProtein, decimal? leftoverCarbs, decimal? leftoverFat,
        decimal? leftoverSodium, decimal? leftoverFiber,
        decimal? foodWeight = null,
        LeftoverBreakdown? breakdown = null)
    {
        try
        {
            string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.GroupRoute}{HsnSvcConfig.ApplyLeftoverRoute}";

            using var content = new MultipartFormDataContent();
            content.Add(ImageMultipartPolicy.CreateContent(imageBytes), "image", fileName);
            content.Add(new StringContent(logId), "logId");
            content.Add(new StringContent(previewTicket), "previewTicket");
            if (breakdown is not null)
                content.Add(new StringContent(breakdown.ToJson()), "breakdownJson");
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            foreach (var (name, value) in new (string, decimal?)[]
            {
                ("leftoverCalories", leftoverCalories), ("leftoverProtein", leftoverProtein), ("leftoverCarbs", leftoverCarbs),
                ("leftoverFat", leftoverFat), ("leftoverSodium", leftoverSodium), ("leftoverFiber", leftoverFiber), ("leftoverWeight", foodWeight)
            })
                if (value.HasValue) content.Add(new StringContent(value.Value.ToString(inv)), name);

            var client = _httpClientFactory?.CreateClient() ?? new HttpClient();
            var headers = await GetAuthHeadersAsync();
            if (headers != null)
                foreach (var h in headers)
                    client.DefaultRequestHeaders.TryAddWithoutValidation(h.Key, h.Value);

            using var response = await client.PostAsync(url, content);
            if (!response.IsSuccessStatusCode) return false;
            var result = JsonSerializer.Deserialize<ResponseModel<object>>(await response.Content.ReadAsStringAsync(),
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
            return result?.IsSuccess() == true;
        }
        catch (Exception ex)
        {
            _logger.LogInformation("[{Operate}] {Message}", OperateType.Update, $"ApplyLeftoverAsync 發生例外: {ex.GetType().Name}");
            return false;
        }
    }

    public async Task<bool> ApplyManualLeftoverAsync(
        string logId, decimal? leftoverWeight,
        decimal? calories, decimal? protein, decimal? carbs, decimal? fat,
        decimal? sodium, decimal? fiber,
        LeftoverBreakdown? breakdown = null, string? expectedBreakdownVersion = null)
    {
        if (!int.TryParse(logId, out var numericLogId) || numericLogId <= 0) return false;
        try
        {
            string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.GroupRoute}{HsnSvcConfig.ApplyLeftoverRoute}";
            var dto = new
            {
                LogId = numericLogId,
                LeftoverWeight = leftoverWeight,
                Calories = calories,
                Protein = protein,
                Carbs = carbs,
                Fat = fat,
                Sodium = sodium,
                Fiber = fiber,
                breakdownJson = breakdown?.ToJson(),
                expectedBreakdownVersion
            };
            var result = await HttpPostDataAsync<ResponseModel<object>>(
                url, await GetAuthHeadersAsync(), "application/json", System.Text.Json.JsonSerializer.Serialize(dto));
            return result?.IsSuccess() == true;
        }
        catch (Exception ex)
        {
            _logger.LogInformation("[{Operate}] {Message}", OperateType.Update,
                $"ApplyManualLeftoverAsync 發生例外: {ex.GetType().Name}");
            return false;
        }
    }

    public async Task<bool> DeleteLeftoverAsync(string logId)
    {
        try
        {
            string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.GroupRoute}{HsnSvcConfig.DeleteLeftoverRoute}";
            // DDM 掛在 hsn 群組且是 MapDelete；results 是 [{"affectedRows":1}]，泛型不可用 bool
            var result = await HttpDeleteDataAsync<ResponseModel<object>>(
                $"{url}?logId={Uri.EscapeDataString(logId)}", await GetAuthHeadersAsync());
            return result?.IsSuccess() == true;
        }
        catch (Exception ex)
        {
            _logger.LogInformation("[{Operate}] {Message}", OperateType.Delete, $"DeleteLeftoverAsync 發生例外: {ex.GetType().Name}");
            return false;
        }
    }

    // DDM 回平坦清單 [{LeafletId, GroupName, Title}]，畫面要的是依疾病分組，
    // 所以在這裡分組並把欄位名對應過去（GroupName→DiseaseName、Title→SheetName）。
    public async Task<List<HealthLeafletGroupDto>?> GetHealthLeafletsAsync()
    {
        try
        {
            string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.LeafletGroupRoute}{HsnSvcConfig.GetLeafletsRoute}";
            var result = await HttpGetDataAsync<ResponseModel<HealthLeafletRowDto>>(url, await GetAuthHeadersAsync());
            if (result?.IsSuccess() != true || result.Results is null)
                return null;

            return result.Results
                .GroupBy(r => string.IsNullOrWhiteSpace(r.GroupName) ? "未分類" : r.GroupName!)
                .Select(g => new HealthLeafletGroupDto
                {
                    DiseaseName = g.Key,
                    Sheets = g.Select(r => new HealthLeafletItemDto
                    {
                        LeafletId = r.LeafletId?.ToString() ?? string.Empty,
                        SheetName = r.Title ?? string.Empty
                    }).ToList()
                })
                .ToList();
        }
        catch (Exception ex)
        {
            _logger.LogInformation("[{Operate}] {Message}", OperateType.Query, $"GetHealthLeafletsAsync 發生例外: {ex.GetType().Name}");
            return null;
        }
    }

    // 注意：HEALTH_LEAFLETS 只有純文字 CONTENT 與 FILE_URL，沒有檔案二進位內容，
    // 因此 FileBase64 目前一定是 null，畫面會顯示「檔案不存在」。
    // 要讓下載真的能用，得先決定單張是要存 PDF 檔還是改用 CONTENT 純文字呈現。
    public async Task<HealthLeafletContentDto?> DownloadHealthLeafletAsync(string leafletId)
    {
        try
        {
            string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.LeafletGroupRoute}{HsnSvcConfig.DownloadLeafletRoute}"
                       + $"?leafletId={Uri.EscapeDataString(leafletId)}";
            var result = await HttpGetDataAsync<ResponseModel<HealthLeafletRowDto>>(url, await GetAuthHeadersAsync());
            var row = result?.IsSuccess() == true ? result.Results?.FirstOrDefault() : null;
            if (row is null) return null;

            return new HealthLeafletContentDto
            {
                LeafletId = row.LeafletId?.ToString() ?? leafletId,
                DiseaseName = row.GroupName ?? string.Empty,
                SheetName = row.Title ?? string.Empty,
                Content = row.Content,
                FileUrl = row.FileUrl
            };
        }
        catch (Exception ex)
        {
            _logger.LogInformation("[{Operate}] {Message}", OperateType.Query, $"DownloadHealthLeafletAsync 發生例外: {ex.GetType().Name}");
            return null;
        }
    }

    public async Task<List<AiJobDto>> GetAiJobsAsync(string? status = null, int limit = 50,
        string? jobType = null, string? entityId = null, bool includeHistory = false)
    {
        var url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.JobsGroupRoute}{HsnSvcConfig.GetUserJobsRoute}";
        var result = await SendJobRequestAsync<List<AiJobDto>>(url, new
        {
            Status = status,
            JobType = jobType,
            EntityId = entityId,
            IncludeHistory = includeHistory,
            Limit = Math.Clamp(limit, 1, 100),
            MineOnly = true
        });
        return result ?? [];
    }

    public Task<AiJobDto?> GetAiJobAsync(Guid jobId)
    {
        var url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.JobsGroupRoute}{HsnSvcConfig.GetJobRoute}";
        return SendJobRequestAsync<AiJobDto>(url, new { JobId = jobId });
    }

    public Task<AiJobDto?> QueueDailyAnalysisAsync(DateTime targetDate)
    {
        var date = targetDate.ToString("yyyy-MM-dd");
        var url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.JobsGroupRoute}{HsnSvcConfig.EnqueueJobRoute}";
        return SendJobRequestAsync<AiJobDto>(url, new
        {
            JobType = "daily_analysis",
            EntityId = date,
            TargetDate = date,
            InputVersion = "2.0",
            MaxAttempts = 3
        });
    }

    public Task<AiJobDto?> QueueMealAnalysisAsync(string logId, DateTime recordDate)
    {
        var date = recordDate.ToString("yyyy-MM-dd");
        var url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.JobsGroupRoute}{HsnSvcConfig.EnqueueJobRoute}";
        return SendJobRequestAsync<AiJobDto>(url, new
        {
            JobType = "meal_analysis",
            EntityId = logId,
            LogId = logId,
            RecordDate = date,
            InputVersion = "2.0",
            MaxAttempts = 3
        });
    }

    public Task<AiJobDto?> QueueHealthyRecipeAsync(string mealType, string sourcePreference, IReadOnlyList<string>? carePlanFoods = null)
    {
        var url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.JobsGroupRoute}{HsnSvcConfig.QueueHealthyRecipeRoute}";
        return SendJobRequestAsync<AiJobDto>(url, new
        {
            MealType = mealType,
            SourcePreference = sourcePreference,
            CarePlanFoods = carePlanFoods ?? []
        });
    }

    public Task<UsageReportDto?> GetUsageReportAsync()
    {
        var url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.UsageReportGroupRoute}{HsnSvcConfig.UsageReportAggregateRoute}";
        return SendJobRequestAsync<UsageReportDto>(url, new { });
    }

    public Task<AiJobDto?> RetryAiJobAsync(Guid jobId)
    {
        var url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.JobsGroupRoute}{HsnSvcConfig.RetryJobRoute}";
        return SendJobRequestAsync<AiJobDto>(url, new { JobId = jobId });
    }

    public async Task<bool> CancelAiJobAsync(Guid jobId)
    {
        var url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.JobsGroupRoute}{HsnSvcConfig.CancelJobRoute}";
        return await SendJobRequestAsync<object>(url, new { JobId = jobId }, successWithoutBody: true) is not null;
    }

    private async Task<T?> SendJobRequestAsync<T>(string url, object body, bool successWithoutBody = false,
        Action<int>? receiveStatus = null)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = JsonContent.Create(body)
            };
            var headers = await GetAuthHeadersAsync();
            if (headers is not null)
                foreach (var header in headers)
                    request.Headers.TryAddWithoutValidation(header.Key, header.Value);

            var client = _httpClientFactory.CreateClient();
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
            receiveStatus?.Invoke((int)response.StatusCode);
            if (!response.IsSuccessStatusCode) return default;
            if (successWithoutBody) return (T)(object)new object();
            if (response.Content.Headers.ContentLength > 128 * 1024) return default;

            await using var stream = await response.Content.ReadAsStreamAsync();
            return await JsonSerializer.DeserializeAsync<T>(stream, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
        }
        catch (Exception ex)
        {
            _logger.LogWarning("AI job API 呼叫失敗：{ExceptionType}", ex.GetType().Name);
            return default;
        }
    }

    private static string FoodSafetyUrl(string action) => $"{HsnSvcConfig.BaseUrl}/food-safety/{action}";

    public Task<FoodSafetyProfile?> GetFoodSafetyProfileAsync() =>
        SendJobRequestAsync<FoodSafetyProfile>(FoodSafetyUrl("profile"), new { });

    public async Task<(int Status, FoodSafetyProfile? Profile)> SaveFoodSafetyProfileAsync(FoodSafetyUpdate update)
    {
        var status = 503;
        var profile = await SendJobRequestAsync<FoodSafetyProfile>(FoodSafetyUrl("save"), update, receiveStatus: code => status = code);
        return (status, profile);
    }

    public Task<FoodConflict[]?> CheckFoodSafetyAsync(FoodSafetyCheck check) =>
        SendJobRequestAsync<FoodConflict[]>(FoodSafetyUrl("check"), check);

    public Task<FoodConflict[]?> GetFoodConflictsAsync(FoodSafetyDay day) =>
        SendJobRequestAsync<FoodConflict[]>(FoodSafetyUrl("alerts"), day);

    public async Task<List<NutritionProductDto>> GetNutritionProductsAsync(bool includeInactive = false)
    {
        var url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.NutritionProductsGroupRoute}{HsnSvcConfig.NutritionProductsListRoute}";
        return await SendJobRequestAsync<List<NutritionProductDto>>(url, new
        {
            IncludeInactive = includeInactive,
            MineOnly = true
        }) ?? [];
    }

    public Task<NutritionProductDto?> SaveNutritionProductAsync(NutritionProductSaveDto request)
    {
        var url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.NutritionProductsGroupRoute}{HsnSvcConfig.NutritionProductsSaveRoute}";
        return SendJobRequestAsync<NutritionProductDto>(url, request);
    }

    public async Task<bool> DeactivateNutritionProductAsync(Guid productId)
    {
        var url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.NutritionProductsGroupRoute}{HsnSvcConfig.NutritionProductsDeactivateRoute}?productId={productId:D}";
        return await SendJobRequestAsync<object>(url, new { }, successWithoutBody: true) is not null;
    }

    public async Task<bool> SaveNutritionProductImageAsync(Guid productId, byte[] bytes, string fileName, string contentType)
    {
        var path = $"/{productId:D}/SaveImage";
        return await SendNutritionImageAsync<object>(path, bytes, fileName, contentType, successWithoutBody: true) is not null;
    }

    public Task<AiJobDto?> QueueNutritionLabelAsync(Guid productId, byte[] bytes, string fileName, string contentType)
    {
        var path = $"/{productId:D}/QueueLabel";
        return SendNutritionImageAsync<AiJobDto>(path, bytes, fileName, contentType);
    }

    public Task<NutritionLabelDraftDto?> GetNutritionLabelDraftAsync(Guid jobId)
    {
        var url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.NutritionProductsGroupRoute}/LabelDraft/Get";
        return SendJobRequestAsync<NutritionLabelDraftDto>(url, new { JobId = jobId });
    }

    public async Task<bool> ConfirmNutritionLabelDraftAsync(NutritionLabelDraftConfirmRequestDto request)
    {
        var url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.NutritionProductsGroupRoute}/LabelDraft/Confirm";
        return await SendJobRequestAsync<object>(url, request, successWithoutBody: true) is not null;
    }

    public Task<NutritionProductUseResultDto?> RecordNutritionProductUseAsync(
        Guid productId, decimal quantity, string unitMode, string mealType, DateTime usedAt, string? notes)
    {
        var url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.NutritionProductsGroupRoute}{HsnSvcConfig.NutritionProductsRecordUseRoute}";
        return SendJobRequestAsync<NutritionProductUseResultDto>(url, new
        {
            ProductId = productId,
            Quantity = quantity,
            UnitMode = unitMode,
            MealType = mealType,
            UsedAt = usedAt,
            Notes = notes
        });
    }

    private async Task<T?> SendNutritionImageAsync<T>(
        string path,
        byte[] bytes,
        string fileName,
        string contentType,
        bool successWithoutBody = false)
    {
        try
        {
            if (bytes.Length == 0 || bytes.Length > 12 * 1024 * 1024) return default;
            using var form = new MultipartFormDataContent();
            var image = new ByteArrayContent(bytes);
            image.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
            form.Add(image, "image", Path.GetFileName(fileName));
            var url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.NutritionProductsGroupRoute}{path}";
            using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = form };
            var headers = await GetAuthHeadersAsync();
            if (headers is not null)
                foreach (var header in headers)
                    request.Headers.TryAddWithoutValidation(header.Key, header.Value);
            using var response = await _httpClientFactory.CreateClient().SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
            if (!response.IsSuccessStatusCode) return default;
            if (successWithoutBody) return (T)(object)new object();
            if (response.Content.Headers.ContentLength > 128 * 1024) return default;
            await using var stream = await response.Content.ReadAsStreamAsync();
            return await JsonSerializer.DeserializeAsync<T>(stream,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Nutrition product image API 呼叫失敗：{ExceptionType}", ex.GetType().Name);
            return default;
        }
    }

    public Task<NutritionTargetDto?> GetNutritionTargetsAsync()
    {
        var url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.NutritionMonitoringGroupRoute}{HsnSvcConfig.GetTargetsRoute}";
        return SendJobRequestAsync<NutritionTargetDto>(url, new { });
    }

    public Task<NutritionTargetDto?> SaveNutritionTargetsAsync(NutritionTargetDto request)
    {
        var url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.NutritionMonitoringGroupRoute}{HsnSvcConfig.SaveTargetsRoute}";
        return SendJobRequestAsync<NutritionTargetDto>(url, request);
    }

    public Task<List<NutritionAlertDto>?> RefreshNutritionAlertsAsync(DateTime targetDate, bool dayComplete)
    {
        var url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.NutritionMonitoringGroupRoute}{HsnSvcConfig.RefreshAlertsRoute}";
        return SendJobRequestAsync<List<NutritionAlertDto>>(url, new
        {
            TargetDate = targetDate.Date,
            DayComplete = dayComplete
        });
    }

    public Task<List<NutritionAlertDto>?> GetNutritionAlertsAsync(DateTime? targetDate = null, bool activeOnly = true)
    {
        var url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.NutritionMonitoringGroupRoute}{HsnSvcConfig.ListAlertsRoute}";
        return SendJobRequestAsync<List<NutritionAlertDto>>(url, new
        {
            TargetDate = targetDate?.Date,
            ActiveOnly = activeOnly
        });
    }

    public async Task<bool> ReadNutritionAlertAsync(Guid alertId)
    {
        var url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.NutritionMonitoringGroupRoute}{HsnSvcConfig.ReadAlertRoute}";
        return await SendJobRequestAsync<object>(url, new { AlertId = alertId }, successWithoutBody: true) is not null;
    }

    public async Task<List<HealthRecordDto>> GetMyHealthHistoryAsync(DateTime? startDate = null, DateTime? endDate = null)
    {
        var url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.HealthGroupRoute}{HsnSvcConfig.GetMyHealthHistoryRoute}";
        var response = await SendJobRequestAsync<ResponseModel<HealthRecordDto>>(url, new
        {
            StartDate = startDate,
            EndDate = endDate
        });
        return response?.Results ?? [];
    }

    #region IApiService 泛型實作

    public virtual async Task<List<TViewModel>?> GetItemListAsync<TViewModel>()
    {
        try
        {
            string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.GroupRoute}{HsnSvcConfig.QueryListRoute}";
            var result = await HttpGetDataAsync<ResponseModel<List<TViewModel>>>(url, await GetAuthHeadersAsync());
            if (result?.IsSuccess() == true && result.Results?.Count > 0)
                return result.Results[0];
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogInformation("[{Operate}] {Message}", OperateType.Query, $"查詢過程發生例外: {ex.GetType().Name}");
            return null;
        }
    }

    public virtual async Task<ResponseModel<bool>?> AddItemAsync<TAddItemModel>(TAddItemModel requestDto)
    {
        try
        {
            string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.GroupRoute}{HsnSvcConfig.AddRoute}";
            return await HttpPostDataAsync<ResponseModel<bool>>(url, null, "application/json", JsonSerializer.Serialize(requestDto));
        }
        catch (Exception ex)
        {
            _logger.LogInformation("[{Operate}] {Message}", OperateType.Query, $"新增項目過程發生例外: {ex.GetType().Name}");
            return GenerateErrorResponse<bool>();
        }
    }

    public virtual async Task<ResponseModel<bool>?> UpdateItemAsync<TUpdateItemModel>(TUpdateItemModel requestDto)
    {
        try
        {
            string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.GroupRoute}{HsnSvcConfig.UpdateRoute}";
            return await HttpPutDataAsync<ResponseModel<bool>>(url, null, "application/json", JsonSerializer.Serialize(requestDto));
        }
        catch (Exception ex)
        {
            _logger.LogInformation("[{Operate}] {Message}", OperateType.Query, $"修改項目過程發生例外: {ex.GetType().Name}");
            return GenerateErrorResponse<bool>();
        }
    }

    public virtual async Task<ResponseModel<bool>?> DeleteItemAsync<TDeleteItemModel>(TDeleteItemModel requestDto)
    {
        try
        {
            string queryString = BuildQueryString(requestDto);
            string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.GroupRoute}{HsnSvcConfig.DeleteRoute}?{queryString}";
            return await HttpDeleteDataAsync<ResponseModel<bool>>(url, null);
        }
        catch (Exception ex)
        {
            _logger.LogInformation("[{Operate}] {Message}", OperateType.Query, $"刪除項目過程發生例外: {ex.GetType().Name}");
            return GenerateErrorResponse<bool>();
        }
    }

    public virtual async Task<ResponseModel<bool>?> BatchDeleteItemAsync<TBatchDeleteItemModel>(TBatchDeleteItemModel requestDto)
    {
        try
        {
            string url = $"{HsnSvcConfig.BaseUrl}{HsnSvcConfig.GroupRoute}{HsnSvcConfig.BatchDeleteRoute}";
            return await HttpPostDataAsync<ResponseModel<bool>>(url, null, "application/json", JsonSerializer.Serialize(requestDto));
        }
        catch (Exception ex)
        {
            _logger.LogInformation("[{Operate}] {Message}", OperateType.Query, $"批次刪除項目過程發生例外: {ex.GetType().Name}");
            return GenerateErrorResponse<bool>();
        }
    }

    #endregion

}
