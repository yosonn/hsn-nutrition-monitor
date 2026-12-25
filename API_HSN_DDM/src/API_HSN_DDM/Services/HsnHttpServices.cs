using API_HSN_DDM.Dtos.Hsn;
using API_HSN_DDM.Exceptions;
using API_HSN_DDM.Interfaces;
using API_HSN_DDM.Models;
using HSN.FoodSafety;
using Microsoft.Extensions.Logging;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace API_HSN_DDM.Services
{
    public class HsnHttpServices : IHsnHttpServices
    {
        private readonly HttpClient _client;
        private readonly ILogger<HsnHttpServices> _logger;
        private readonly IHttpContextAccessor _httpContextAccessor;

        private static readonly JsonSerializerOptions _jsonOpts = new()
        {
            PropertyNameCaseInsensitive = true
        };

        private readonly NutritionJobSignal? _signal;

        public HsnHttpServices(HttpClient client, ILogger<HsnHttpServices> logger, IHttpContextAccessor httpContextAccessor,
            NutritionJobSignal? signal = null)
        {
            _signal = signal;
            _client = client;
            _logger = logger;
            _httpContextAccessor = httpContextAccessor;
        }

        private void AttachAuthHeader(HttpRequestMessage req)
        {
            var authHeader = _httpContextAccessor.HttpContext?.Request.Headers["Authorization"].FirstOrDefault();
            if (!string.IsNullOrEmpty(authHeader))
                req.Headers.TryAddWithoutValidation("Authorization", authHeader);
        }

        private static void ThrowIfUnauthorized(HttpResponseMessage response)
        {
            if (response.StatusCode == HttpStatusCode.Unauthorized)
                throw new UpstreamUnauthorizedException();
        }

        private async Task<ResponseModel<T>?> SendJsonAsync<T>(HttpMethod method, string path, object? body)
        {
            try
            {
                var json = body != null ? JsonSerializer.Serialize(body) : "{}";
                using var content = new StringContent(json, Encoding.UTF8, "application/json");
                using var req = new HttpRequestMessage(method, path) { Content = content };
                AttachAuthHeader(req);
                var response = await _client.SendAsync(req);
                ThrowIfUnauthorized(response);
                if (response.IsSuccessStatusCode)
                {
                    var raw = await response.Content.ReadAsStringAsync();
                    return JsonSerializer.Deserialize<ResponseModel<T>>(raw, _jsonOpts);
                }
                _logger.LogWarning("{Route} 回應 {StatusCode}", RouteOnly(path), response.StatusCode);
                return Error<T>(response.StatusCode.ToString());
            }
            catch (UpstreamUnauthorizedException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError("{Route} 呼叫失敗，例外類型 {ExceptionType}", RouteOnly(path), ex.GetType().Name);
                return UpstreamFailure<T>();
            }
        }

        private Task<ResponseModel<T>?> PostJsonAsync<T>(string path, object? body) =>
            SendJsonAsync<T>(HttpMethod.Post, path, body);

        private const string FoodSafetyRoute = "/hsn/food-safety";

        public Task<FoodSafetyProfile?> GetFoodSafetyProfileAsync() =>
            SendRawAsync<FoodSafetyProfile>(HttpMethod.Post, FoodSafetyRoute + "/profile");

        public Task<FoodConflict[]?> CheckFoodSafetyAsync(FoodSafetyCheck food) =>
            SendRawAsync<FoodConflict[]>(HttpMethod.Post, FoodSafetyRoute + "/check", food);

        public Task<FoodConflict[]?> GetFoodConflictsAsync(FoodSafetyDay day) =>
            SendRawAsync<FoodConflict[]>(HttpMethod.Post, FoodSafetyRoute + "/alerts", day);

        public async Task<(int Status, FoodSafetyProfile? Profile)> SaveFoodSafetyProfileAsync(FoodSafetyUpdate update)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, FoodSafetyRoute + "/save")
                { Content = JsonContent.Create(update) };
                AttachAuthHeader(request);
                using var response = await _client.SendAsync(request);
                ThrowIfUnauthorized(response);
                return ((int)response.StatusCode, response.IsSuccessStatusCode
                    ? await response.Content.ReadFromJsonAsync<FoodSafetyProfile>(_jsonOpts) : null);
            }
            catch (UpstreamUnauthorizedException) { throw; }
            catch (Exception ex)
            {
                _logger.LogWarning("Food safety profile save failed: {Type}", ex.GetType().Name);
                return (503, null);
            }
        }

        private async Task<T?> SendRawAsync<T>(HttpMethod method, string path, object? body = null)
        {
            try
            {
                using var request = new HttpRequestMessage(method, path);
                if (body is not null)
                    request.Content = JsonContent.Create(body);
                AttachAuthHeader(request);
                using var response = await _client.SendAsync(request);
                ThrowIfUnauthorized(response);
                if (!response.IsSuccessStatusCode) return default;
                return await response.Content.ReadFromJsonAsync<T>(_jsonOpts);
            }
            catch (UpstreamUnauthorizedException) { throw; }
            catch (Exception ex)
            {
                _logger.LogError("{Route} 呼叫失敗，例外類型 {ExceptionType}", RouteOnly(path), ex.GetType().Name);
                return default;
            }
        }

        private async Task<bool> SendRawSuccessAsync(HttpMethod method, string path, object? body = null)
        {
            try
            {
                using var request = new HttpRequestMessage(method, path);
                if (body is not null) request.Content = JsonContent.Create(body);
                AttachAuthHeader(request);
                using var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
                ThrowIfUnauthorized(response);
                return response.IsSuccessStatusCode;
            }
            catch (UpstreamUnauthorizedException) { throw; }
            catch (Exception ex)
            {
                _logger.LogError("{Route} 呼叫失敗，例外類型 {ExceptionType}", RouteOnly(path), ex.GetType().Name);
                return false;
            }
        }

    private static ResponseModel<T> Error<T>(string message) =>
        new() { Status = ResponseStatus.Failed, Description = message, Results = null };

    private static string RouteOnly(string path) => path.Split('?', 2)[0];

    private static ResponseModel<T> UpstreamFailure<T>() =>
        Error<T>("上游服務暫時無法使用");

        private Task<ResponseModel<T>?> PutJsonAsync<T>(string path, object? body) =>
            SendJsonAsync<T>(HttpMethod.Put, path, body);

        private async Task<ResponseModel<T>?> GetAsync<T>(string path)
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, path);
                AttachAuthHeader(req);
                var response = await _client.SendAsync(req);
                ThrowIfUnauthorized(response);
                if (response.IsSuccessStatusCode)
                {
                    var raw = await response.Content.ReadAsStringAsync();
                    return JsonSerializer.Deserialize<ResponseModel<T>>(raw, _jsonOpts);
                }
                _logger.LogWarning("{Route} 回應 {StatusCode}", RouteOnly(path), response.StatusCode);
                return Error<T>(response.StatusCode.ToString());
            }
            catch (UpstreamUnauthorizedException) { throw; }
            catch (Exception ex)
            {
                _logger.LogError("{Route} 呼叫失敗，例外類型 {ExceptionType}", RouteOnly(path), ex.GetType().Name);
                return UpstreamFailure<T>();
            }
        }

        private async Task<ResponseModel<T>?> DeleteAsync<T>(string path)
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Delete, path);
                AttachAuthHeader(req);
                var response = await _client.SendAsync(req);
                ThrowIfUnauthorized(response);
                if (response.IsSuccessStatusCode)
                {
                    var raw = await response.Content.ReadAsStringAsync();
                    return JsonSerializer.Deserialize<ResponseModel<T>>(raw, _jsonOpts);
                }
                _logger.LogWarning("{Route} 回應 {StatusCode}", RouteOnly(path), response.StatusCode);
                return Error<T>(response.StatusCode.ToString());
            }
            catch (UpstreamUnauthorizedException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError("{Route} 呼叫失敗，例外類型 {ExceptionType}", RouteOnly(path), ex.GetType().Name);
                return UpstreamFailure<T>();
            }
        }

        public async Task<object?> LoginAsync(string username, string password)
        {
            try
            {
                var json = JsonSerializer.Serialize(new { username, password });
                using var content = new StringContent(json, Encoding.UTF8, "application/json");
                var response = await _client.PostAsync("/auth/login", content);
                if (response.IsSuccessStatusCode)
                {
                    var raw = await response.Content.ReadAsStringAsync();
                    return JsonSerializer.Deserialize<object>(raw, _jsonOpts);
                }
                return null;
            }
            catch (Exception ex)
            {
                _logger.LogError("LoginAsync 呼叫失敗，例外類型 {ExceptionType}", ex.GetType().Name);
                return null;
            }
        }

        public async Task<object?> RegisterAsync(string username, string password, string? displayName = null)
        {
            try
            {
                var json = JsonSerializer.Serialize(new { username, password, displayName });
                using var content = new StringContent(json, Encoding.UTF8, "application/json");
                using var req = new HttpRequestMessage(HttpMethod.Post, "/auth/register") { Content = content };
                // 註冊是匿名流程，不轉送 Authorization；上游 /auth/register 亦為 AllowAnonymous
                var response = await _client.SendAsync(req);
                var raw = await response.Content.ReadAsStringAsync();
                return JsonSerializer.Deserialize<object>(raw, _jsonOpts);
            }
            catch (Exception ex)
            {
                _logger.LogError("RegisterAsync 呼叫失敗，例外類型 {ExceptionType}", ex.GetType().Name);
                return null;
            }
        }

        public async Task<object?> ChangePasswordAsync(string username, string oldPassword, string newPassword)
        {
            try
            {
                var json = JsonSerializer.Serialize(new { username, oldPassword, newPassword });
                using var content = new StringContent(json, Encoding.UTF8, "application/json");
                using var req = new HttpRequestMessage(HttpMethod.Post, "/auth/change-password") { Content = content };
                AttachAuthHeader(req);
                var response = await _client.SendAsync(req);
                ThrowIfUnauthorized(response);
                var raw = await response.Content.ReadAsStringAsync();
                return JsonSerializer.Deserialize<object>(raw, _jsonOpts);
            }
            catch (UpstreamUnauthorizedException) { throw; }
            catch (Exception ex)
            {
                _logger.LogError("ChangePasswordAsync 呼叫失敗，例外類型 {ExceptionType}", ex.GetType().Name);
                return null;
            }
        }

        public async Task<object?> GetAccountListAsync()
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, "/auth/accounts");
                AttachAuthHeader(req);
                var response = await _client.SendAsync(req);
                ThrowIfUnauthorized(response);
                if (response.IsSuccessStatusCode)
                {
                    var raw = await response.Content.ReadAsStringAsync();
                    return JsonSerializer.Deserialize<object>(raw, _jsonOpts);
                }
                return null;
            }
            catch (UpstreamUnauthorizedException) { throw; }
            catch (Exception ex)
            {
                _logger.LogError("GetAccountListAsync 呼叫失敗，例外類型 {ExceptionType}", ex.GetType().Name);
                return null;
            }
        }

        public async Task<object?> DeleteAccountAsync(string username)
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Delete, $"/auth/account?username={Uri.EscapeDataString(username)}");
                AttachAuthHeader(req);
                var response = await _client.SendAsync(req);
                ThrowIfUnauthorized(response);
                var raw = await response.Content.ReadAsStringAsync();
                return JsonSerializer.Deserialize<object>(raw, _jsonOpts);
            }
            catch (UpstreamUnauthorizedException) { throw; }
            catch (Exception ex)
            {
                _logger.LogError("DeleteAccountAsync 呼叫失敗，例外類型 {ExceptionType}", ex.GetType().Name);
                return null;
            }
        }

        public async Task<ResponseModel<UserProfileDto>?> GetUserProfileAsync(string employeeId)
        {
            var userId = await ResolveUserIdAsync(employeeId);
            if (userId == null) return Error<UserProfileDto>("找不到使用者：" + employeeId);
            return await PostJsonAsync<UserProfileDto>("/hsn/user/profile", new { UserId = userId });
        }

        public async Task<ResponseModel<DietLogDetailDto>?> GetDietLogsAsync(string employeeId, DateTime targetDate,
            int? logId = null, bool includePhotos = true)
        {
            var userId = await ResolveUserIdAsync(employeeId);
            if (userId == null) return Error<DietLogDetailDto>("找不到使用者：" + employeeId);
            return await PostJsonAsync<DietLogDetailDto>("/hsn/meal/logs",
                new { UserId = userId, TargetDate = targetDate, LogId = logId, IncludePhotos = includePhotos });
        }

        public Task<ResponseModel<MealNutritionInputDto>?> GetMealNutritionInputAsync(int logId) =>
            PostJsonAsync<MealNutritionInputDto>("/hsn/meal/estimate-input", new { LogId = logId });

        public Task<ResponseModel<object>?> FillMealNutritionEstimateAsync(int logId, MealNutritionInputDto input, MealEstimate estimate) =>
            PostJsonAsync<object>("/hsn/meal/estimate-fill", new
            {
                LogId = logId, input.AnalysisId, input.MealName, input.Ingredients,
                OriginalWeight = input.FoodWeight, EstimatedWeight = estimate.Weight,
                Calories = estimate.Values.CaloriesKcal, Protein = estimate.Values.ProteinG,
                Carbs = estimate.Values.CarbsG, Fat = estimate.Values.FatG,
                Sodium = estimate.Values.SodiumMg, Fiber = estimate.Values.FiberG,
                NutritionNote = estimate.Note
            });

        public async Task<ResponseModel<DashboardSummaryDto>?> GetDashboardSummaryAsync(string employeeId, DateTime targetDate)
        {
            var userId = await ResolveUserIdAsync(employeeId);
            if (userId == null) return Error<DashboardSummaryDto>("找不到使用者：" + employeeId);
            return await PostJsonAsync<DashboardSummaryDto>("/hsn/dashboard/summary", new { UserId = userId, TargetDate = targetDate });
        }

        public Task<ResponseModel<UserResponseDto>?> GetUserListAsync() =>
            PostJsonAsync<UserResponseDto>("/hsn/user/list", null);

        // 打 /hsn/user/get-by-id 而不是 /hsn/user/profile：
        // profile 回的是健康資料（UserName/GENDER/WEIGHT…），沒有 UserId 與 CreatedAt，
        // 硬套 UserResponseDto 會讓這兩個欄位固定是 null。
        public Task<ResponseModel<UserResponseDto>?> GetUserByIdAsync(string userId) =>
            PostJsonAsync<UserResponseDto>("/hsn/user/get-by-id", new { UserId = userId });

        public Task<ResponseModel<UserResponseDto>?> CreateUserAsync(UserCreateDto dto) =>
            PostJsonAsync<UserResponseDto>("/hsn/user/name", new { dto.UserName });

        public Task<ResponseModel<UserResponseDto>?> UpdateUserAsync(UserUpdateDto dto) =>
            PostJsonAsync<UserResponseDto>("/hsn/user/update", dto);

        // 對外以員工編號為主，與 GetUserProfile / GetDietLogs 等端點一致；
        // 仍接受直接指定數字 UserId，方便 Swagger 或既有呼叫端。
        public async Task<ResponseModel<HealthMetricResponseDto>?> RecordHealthMetricAsync(HealthMetricCreateDto dto)
        {
            int? userId = dto.UserId > 0 ? dto.UserId : await ResolveUserIdAsync(dto.EmployeeId);
            if (userId == null)
                return Error<HealthMetricResponseDto>("找不到使用者：" + dto.EmployeeId);

            return await PostJsonAsync<HealthMetricResponseDto>("/hsn/user/health-metrics", new
            {
                UserId = userId,
                dto.Height,
                dto.Weight,
                dto.BloodGlucose,
                dto.BloodPressure,
                dto.ActivityFactor,
                dto.StressFactor
            });
        }

        public Task<ResponseModel<HealthMetricResponseDto>?> GetLatestHealthMetricAsync(string userId) =>
            PostJsonAsync<HealthMetricResponseDto>("/hsn/health/latest", new { UserId = userId });

        public Task<ResponseModel<HealthMetricResponseDto>?> GetHealthMetricHistoryAsync(HealthMetricQueryDto dto) =>
            PostJsonAsync<HealthMetricResponseDto>("/hsn/health/history", dto);

        public Task<ResponseModel<DiseaseCategoryResponseDto>?> GetDiseaseCategoriesAsync() =>
            PostJsonAsync<DiseaseCategoryResponseDto>("/hsn/disease/categories", null);

        public async Task<ResponseModel<UserDiseaseResponseDto>?> GetUserDiseasesAsync(string employeeId)
        {
            var userId = await ResolveUserIdAsync(employeeId);
            if (userId == null) return Error<UserDiseaseResponseDto>("找不到使用者：" + employeeId);
            return await PostJsonAsync<UserDiseaseResponseDto>("/hsn/disease/user-list", new { UserId = userId });
        }

        public async Task<ResponseModel<UserDiseaseResponseDto>?> AddUserDiseaseAsync(UserDiseaseCreateDto dto)
        {
            var userId = await ResolveUserIdAsync(dto.EmployeeId);
            if (userId == null) return Error<UserDiseaseResponseDto>("找不到使用者：" + dto.EmployeeId);
            return await PostJsonAsync<UserDiseaseResponseDto>("/hsn/user/disease", new { UserId = userId, dto.CategoryId });
        }

        public Task<ResponseModel<object>?> RemoveUserDiseaseAsync(string userDiseaseId) =>
            PostJsonAsync<object>("/hsn/disease/user-remove", new { UserDiseaseId = userDiseaseId });

        // ===== 飲食禁忌與過敏原 =====

        public Task<ResponseModel<DietRestrictionCategoryDto>?> GetDietRestrictionCategoriesAsync() =>
            PostJsonAsync<DietRestrictionCategoryDto>("/hsn/restriction/categories", null);

        public async Task<ResponseModel<UserDietRestrictionDto>?> GetUserDietRestrictionsAsync(string employeeId)
        {
            var userId = await ResolveUserIdAsync(employeeId);
            if (userId == null) return Error<UserDietRestrictionDto>("找不到使用者：" + employeeId);
            return await PostJsonAsync<UserDietRestrictionDto>("/hsn/restriction/user-list", new { UserId = userId });
        }

        public async Task<ResponseModel<UserDietRestrictionDto>?> AddUserDietRestrictionAsync(UserDietRestrictionCreateDto dto)
        {
            var userId = await ResolveUserIdAsync(dto.EmployeeId);
            if (userId == null) return Error<UserDietRestrictionDto>("找不到使用者：" + dto.EmployeeId);
            return await PostJsonAsync<UserDietRestrictionDto>("/hsn/user/restriction", new { UserId = userId, dto.RestrictionId });
        }

        public Task<ResponseModel<object>?> RemoveUserDietRestrictionAsync(string userRestrictionId) =>
            PostJsonAsync<object>("/hsn/restriction/user-remove", new { UserRestrictionId = userRestrictionId });

        public Task<ResponseModel<RecipeResponseDto>?> GetRecipeListAsync(RecipeQueryDto dto) =>
            PostJsonAsync<RecipeResponseDto>("/hsn/recipe/list", dto);

        public Task<ResponseModel<RecipeResponseDto>?> GetRecipeByIdAsync(string recipeId) =>
            PostJsonAsync<RecipeResponseDto>("/hsn/recipe/detail", new { RecipeId = recipeId });

        public Task<ResponseModel<object>?> UpdateRecipeNutritionAsync(NutritionUpdateDto dto) =>
            PostJsonAsync<object>("/hsn/ai/nutrition", new
            {
                dto.RecipeId,
                dto.Protein,
                dto.Calories,
                dto.Carbs,
                dto.Fat
            });

        public Task<ResponseModel<object>?> AddRecipeDishAsync(RecipeDishCreateDto dto) =>
            PostJsonAsync<object>("/hsn/ai/dish", new
            {
                dto.RecipeId,
                dto.DishName,
                dto.Amount
            });

        public Task<ResponseModel<PhotoResponseDto>?> GetPhotosByLogAsync(string logId) =>
            PostJsonAsync<PhotoResponseDto>("/hsn/photo/by-log", new { LogId = logId });

        public Task<ResponseModel<PhotoResponseDto>?> GetPhotoByIdAsync(string photoId) =>
            PostJsonAsync<PhotoResponseDto>("/hsn/photo/by-id", new { PhotoId = photoId });

        public async Task<ResponseModel<SaveMealPhotoResponseDto>?> SaveMealPhotoAsync(
        byte[] imageBytes, string fileName,
        string employeeId, string? mealType, DateTime? recordDate, string gpuResultJson,
        decimal? calories = null, decimal? protein = null, decimal? carbs = null, decimal? fat = null,
        decimal? sodium = null, decimal? fiber = null, decimal? confidence = null,
        string? warningsJson = null, bool? needsManualReview = null,
        string? mealName = null, string? ingredients = null, string? portion = null, string? notes = null,
        decimal? foodWeight = null, int estimatedNutrients = 0, Guid? submissionId = null)
        {
            try
            {
                // API_HSN 的 UserId 是 int，直接把員工編號送過去會 int.TryParse 失敗
                var userId = await ResolveUserIdAsync(employeeId);
                if (userId == null)
                    return Error<SaveMealPhotoResponseDto>("找不到使用者：" + employeeId);

                var inv = System.Globalization.CultureInfo.InvariantCulture;
                using var content = new MultipartFormDataContent();
                var imageContent = new ByteArrayContent(imageBytes);
                if (!ImageInputValidator.TryDetectContentType(imageBytes, out var detectedContentType))
                    return Error<SaveMealPhotoResponseDto>("圖片內容格式無效");
                imageContent.Headers.ContentType = MediaTypeHeaderValue.Parse(detectedContentType);
                content.Add(imageContent, "Photo", fileName);
                content.Add(new StringContent(userId.Value.ToString(inv)), "UserId");
                if (submissionId is { } draft)
                    content.Add(new StringContent(draft.ToString("D")), "SubmissionId");
                content.Add(new StringContent(mealType ?? ""), "MealType");
                content.Add(new StringContent(gpuResultJson), "GpuResultJson");
                if (recordDate.HasValue)
                    content.Add(new StringContent(recordDate.Value.ToString("yyyy-MM-dd HH:mm:ss")), "RecordDate");
                if (calories.HasValue)
                    content.Add(new StringContent(calories.Value.ToString(inv)), "Calories");
                if (protein.HasValue)
                    content.Add(new StringContent(protein.Value.ToString(inv)), "Protein");
                if (carbs.HasValue)
                    content.Add(new StringContent(carbs.Value.ToString(inv)), "Carbs");
                if (fat.HasValue)
                    content.Add(new StringContent(fat.Value.ToString(inv)), "Fat");
                if (sodium.HasValue)
                    content.Add(new StringContent(sodium.Value.ToString(inv)), "Sodium");
                if (fiber.HasValue)
                    content.Add(new StringContent(fiber.Value.ToString(inv)), "Fiber");
                if (confidence.HasValue)
                    content.Add(new StringContent(confidence.Value.ToString(inv)), "Confidence");
                content.Add(new StringContent(string.IsNullOrWhiteSpace(warningsJson) ? "[]" : warningsJson), "WarningsJson");
                content.Add(new StringContent((needsManualReview ?? true).ToString(inv)), "NeedsManualReview");
                if (!string.IsNullOrWhiteSpace(mealName))
                    content.Add(new StringContent(mealName), "MealName");
                if (!string.IsNullOrWhiteSpace(ingredients))
                    content.Add(new StringContent(ingredients), "Ingredients");
                if (!string.IsNullOrWhiteSpace(portion))
                    content.Add(new StringContent(portion), "Portion");
                if (!string.IsNullOrWhiteSpace(notes))
                    content.Add(new StringContent(notes), "Notes");
                if (foodWeight.HasValue)
                    content.Add(new StringContent(foodWeight.Value.ToString(inv)), "FoodWeight");
                content.Add(new StringContent(estimatedNutrients.ToString(inv)), "EstimatedNutrients");

                using var req = new HttpRequestMessage(HttpMethod.Post, "/hsn/meal/upload-complete") { Content = content };
                AttachAuthHeader(req);
                var response = await _client.SendAsync(req);
                ThrowIfUnauthorized(response);
                if (response.IsSuccessStatusCode)
                {
                    var raw = await response.Content.ReadAsStringAsync();
                    return JsonSerializer.Deserialize<ResponseModel<SaveMealPhotoResponseDto>>(raw, _jsonOpts);
                }
                return Error<SaveMealPhotoResponseDto>(response.StatusCode.ToString());
            }
            catch (UpstreamUnauthorizedException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError("SaveMealPhotoAsync 呼叫失敗，例外類型 {ExceptionType}", ex.GetType().Name);
                return Error<SaveMealPhotoResponseDto>("目前無法儲存餐點，請稍後再試。");
            }
        }

        public async Task SaveMealPhotoAsync(
     string filePath, string fileName,
     string employeeId, string? mealType, DateTime? recordDate, string gpuResultJson,
     decimal? calories = null, decimal? protein = null, decimal? carbs = null, decimal? fat = null,
     decimal? sodium = null, decimal? fiber = null, decimal? confidence = null,
     string? warningsJson = null, bool? needsManualReview = null,
     string? mealName = null, string? ingredients = null, string? portion = null, string? notes = null,
     decimal? foodWeight = null)
        {
            try
            {
                var imageBytes = await File.ReadAllBytesAsync(filePath);
                await SaveMealPhotoAsync(imageBytes, fileName, employeeId, mealType, recordDate, gpuResultJson,
                    calories, protein, carbs, fat, sodium, fiber, confidence, warningsJson, needsManualReview,
                    mealName, ingredients, portion, notes, foodWeight);
            }
            catch (Exception ex)
            {
                _logger.LogError("SaveMealPhotoAsync(filePath) 呼叫失敗，例外類型 {ExceptionType}", ex.GetType().Name);
            }
        }

        // ===== 新增 API =====

        private async Task<int?> ResolveUserIdAsync(string employeeId)
        {
            var result = await PostJsonAsync<UserResponseDto>("/hsn/user/ensure-exists", new { EmployeeId = employeeId });
            return result?.Results?.FirstOrDefault()?.UserId;
        }

        public async Task<object?> GetDietLogHistoryAsync(string employeeId, int daysBack, int pageNumber = 1, int pageSize = 10)
        {
            var userId = await ResolveUserIdAsync(employeeId);
            if (userId == null) return new { status = 0, description = "找不到使用者：" + employeeId, results = (object?)null, error = "找不到使用者：" + employeeId };
            try
            {
                var json = System.Text.Json.JsonSerializer.Serialize(new { UserId = userId, DaysBack = daysBack, PageNumber = pageNumber, PageSize = pageSize });
                using var content = new System.Net.Http.StringContent(json, Encoding.UTF8, "application/json");
                using var req = new HttpRequestMessage(HttpMethod.Post, "/hsn/meal/history") { Content = content };
                AttachAuthHeader(req);
                var response = await _client.SendAsync(req);
                ThrowIfUnauthorized(response);
                var raw = await response.Content.ReadAsStringAsync();
                return System.Text.Json.JsonSerializer.Deserialize<object>(raw, _jsonOpts);
            }
            catch (UpstreamUnauthorizedException) { throw; }
            catch (Exception ex)
            {
                _logger.LogError("GetDietLogHistoryAsync 呼叫失敗，例外類型 {ExceptionType}", ex.GetType().Name);
                return null;
            }
        }

        public async Task<ResponseModel<DailyFeedbackDto>?> GetDailyFeedbackAsync(string employeeId, DateTime targetDate)
        {
            var userId = await ResolveUserIdAsync(employeeId);
            if (userId == null) return Error<DailyFeedbackDto>("找不到使用者：" + employeeId);
            return await PostJsonAsync<DailyFeedbackDto>("/hsn/meal/daily-feedback", new { UserId = userId, TargetDate = targetDate });
        }

        public Task<ResponseModel<UserResponseDto>?> EnsureUserExistsAsync(EnsureUserRequestDto dto) =>
            PostJsonAsync<UserResponseDto>("/hsn/user/ensure-exists", new { EmployeeId = dto.EmployeeId });

        public Task<ResponseModel<object>?> DeleteDietLogAsync(int logId) =>
            DeleteAsync<object>($"/hsn/meal/log?logId={logId}");

        public Task<ResponseModel<object>?> UpdateDietLogAsync(UpdateDietLogRequestDto dto) =>
            PutJsonAsync<object>("/hsn/meal/log", dto);

        public async Task<ResponseModel<LeftoverSaveResponseDto>?> ApplyLeftoverAsync(ApplyLeftoverRequestDto dto, byte[]? photoBytes, string? fileName)
        {
            try
            {
                using var content = new MultipartFormDataContent();
                content.Add(new StringContent(dto.LogId.ToString(CultureInfo.InvariantCulture)), "LogId");
                if (dto.Calories.HasValue) content.Add(new StringContent(dto.Calories.Value.ToString(CultureInfo.InvariantCulture)), "Calories");
                if (dto.Protein.HasValue) content.Add(new StringContent(dto.Protein.Value.ToString(CultureInfo.InvariantCulture)), "Protein");
                if (dto.Carbs.HasValue) content.Add(new StringContent(dto.Carbs.Value.ToString(CultureInfo.InvariantCulture)), "Carbs");
                if (dto.Fat.HasValue) content.Add(new StringContent(dto.Fat.Value.ToString(CultureInfo.InvariantCulture)), "Fat");
                if (dto.Sodium.HasValue) content.Add(new StringContent(dto.Sodium.Value.ToString(CultureInfo.InvariantCulture)), "Sodium");
                if (dto.Fiber.HasValue) content.Add(new StringContent(dto.Fiber.Value.ToString(CultureInfo.InvariantCulture)), "Fiber");
                if (dto.LeftoverWeight.HasValue) content.Add(new StringContent(dto.LeftoverWeight.Value.ToString(CultureInfo.InvariantCulture)), "LeftoverWeight");
                if (dto.BreakdownJson is not null) content.Add(new StringContent(dto.BreakdownJson), "BreakdownJson");
                if (dto.ExpectedBreakdownVersion is not null) content.Add(new StringContent(dto.ExpectedBreakdownVersion), "ExpectedBreakdownVersion");
                if (photoBytes != null && fileName != null)
                {
                    var imageContent = new ByteArrayContent(photoBytes);
                    if (!ImageInputValidator.TryDetectContentType(photoBytes, out var detectedContentType))
                        return Error<LeftoverSaveResponseDto>("剩食圖片內容格式無效");
                    imageContent.Headers.ContentType = MediaTypeHeaderValue.Parse(detectedContentType);
                    content.Add(imageContent, "Photo", fileName);
                }
                using var req = new HttpRequestMessage(HttpMethod.Post, "/hsn/meal/apply-leftover") { Content = content };
                AttachAuthHeader(req);
                var response = await _client.SendAsync(req);
                ThrowIfUnauthorized(response);
                if (response.IsSuccessStatusCode)
                {
                    var raw = await response.Content.ReadAsStringAsync();
                    return JsonSerializer.Deserialize<ResponseModel<LeftoverSaveResponseDto>>(raw, _jsonOpts);
                }
                return Error<LeftoverSaveResponseDto>(response.StatusCode.ToString());
            }
            catch (UpstreamUnauthorizedException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError("ApplyLeftoverAsync 呼叫失敗，例外類型 {ExceptionType}", ex.GetType().Name);
                return Error<LeftoverSaveResponseDto>("目前無法更新剩食，請稍後再試。");
            }
        }

        public Task<ResponseModel<LeftoverSaveResponseDto>?> DeleteLeftoverAsync(int logId) =>
            DeleteAsync<LeftoverSaveResponseDto>($"/hsn/meal/leftover?logId={logId}");

        // ===== 0629 新增 =====

        public async Task<ResponseModel<object>?> GetDailyAnalysisAsync(string employeeId, DateTime targetDate)
        {
            var userId = await ResolveUserIdAsync(employeeId);
            if (userId == null) return Error<object>("找不到使用者：" + employeeId);
            return await PostJsonAsync<object>("/hsn/user/daily-analysis", new { UserId = userId, TargetDate = targetDate });
        }

        public Task<ResponseModel<object>?> UpdateUserProfileAsync(UpdateUserProfileRequestDto dto) =>
            PostJsonAsync<object>("/hsn/user/update-profile", new
            {
                dto.EmployeeId,
                dto.Gender,
                dto.Birthday,
                dto.ExperienceMode,
                dto.Medications
            });

        public Task<ResponseModel<object>?> GetHealthLeafletsAsync() =>
            GetAsync<object>("/hsn/health/leaflets");

        public Task<ResponseModel<object>?> DownloadHealthLeafletAsync(string leafletId) =>
            GetAsync<object>($"/hsn/health/leaflet?leafletId={Uri.EscapeDataString(leafletId)}");

        private AiJobDto? NotifyIfQueued(AiJobDto? job)
        {
            if (job?.Status == "queued") _signal?.Notify();
            return job;
        }

        public async Task<AiJobDto?> EnqueueAiJobAsync(AiJobEnqueueRequestDto request) =>
            NotifyIfQueued(await SendRawAsync<AiJobDto>(HttpMethod.Post, "/jobs/enqueue", request));

        public Task<IReadOnlyList<AiJobDto>?> GetAiJobsAsync(AiJobListRequestDto request) =>
            SendRawAsync<IReadOnlyList<AiJobDto>>(HttpMethod.Post, "/jobs/list", request);

        public Task<long?> GetAiContextVersionAsync() => SendRawAsync<long?>(HttpMethod.Get, "/jobs/context-version");

        public Task<AiJobDto?> GetAiJobAsync(Guid jobId) =>
            SendRawAsync<AiJobDto>(HttpMethod.Post, "/jobs/get", new { jobId });

        public Task<bool> CancelAiJobAsync(Guid jobId) =>
            SendRawSuccessAsync(HttpMethod.Post, "/jobs/cancel", new { jobId });

        public async Task<AiJobDto?> RetryAiJobAsync(Guid jobId) =>
            NotifyIfQueued(await SendRawAsync<AiJobDto>(HttpMethod.Post, "/jobs/manual-retry", new { jobId }));

        public Task<IReadOnlyList<NutritionProductDto>?> GetNutritionProductsAsync(NutritionProductListRequestDto request) =>
            SendRawAsync<IReadOnlyList<NutritionProductDto>>(HttpMethod.Post, "/nutrition-products/list", request);

        public Task<NutritionProductDto?> GetNutritionProductAsync(Guid productId) =>
            SendRawAsync<NutritionProductDto>(HttpMethod.Post, $"/nutrition-products/get?productId={productId:D}");

        public Task<NutritionProductDto?> SaveNutritionProductAsync(NutritionProductSaveDto request) =>
            SendRawAsync<NutritionProductDto>(HttpMethod.Post, "/nutrition-products/save", request);

        public Task<bool> DeactivateNutritionProductAsync(Guid productId) =>
            SendRawSuccessAsync(HttpMethod.Post, $"/nutrition-products/deactivate?productId={productId:D}");

        public async Task<NutritionProductImageDto?> GetNutritionProductImageAsync(Guid productId)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, $"/nutrition-products/{productId:D}/image");
                AttachAuthHeader(request);
                using var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
                ThrowIfUnauthorized(response);
                if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > 12 * 1024 * 1024) return null;
                var bytes = await response.Content.ReadAsByteArrayAsync();
                if (bytes.Length == 0 || bytes.Length > 12 * 1024 * 1024) return null;
                return new NutritionProductImageDto
                {
                    Bytes = bytes,
                    ContentType = response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream"
                };
            }
            catch (UpstreamUnauthorizedException) { throw; }
            catch (Exception ex)
            {
                _logger.LogError("Nutrition product image 讀取失敗，例外類型 {ExceptionType}", ex.GetType().Name);
                return null;
            }
        }

        public async Task<bool> SaveNutritionProductImageAsync(Guid productId, byte[] bytes, string fileName, string contentType)
        {
            try
            {
                using var form = new MultipartFormDataContent();
                var image = new ByteArrayContent(bytes);
                image.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
                form.Add(image, "image", ImageInputValidator.SafeFileName(fileName));
                using var request = new HttpRequestMessage(HttpMethod.Post, $"/nutrition-products/{productId:D}/image") { Content = form };
                AttachAuthHeader(request);
                using var response = await _client.SendAsync(request);
                ThrowIfUnauthorized(response);
                return response.IsSuccessStatusCode;
            }
            catch (UpstreamUnauthorizedException) { throw; }
            catch (Exception ex)
            {
                _logger.LogError("Nutrition product image 儲存失敗，例外類型 {ExceptionType}", ex.GetType().Name);
                return false;
            }
        }

        public Task<NutritionProductUseResultDto?> RecordNutritionProductUseAsync(NutritionProductUseRequestDto request) =>
            SendRawAsync<NutritionProductUseResultDto>(HttpMethod.Post, "/nutrition-products/record-use", request);

        public Task<NutritionLabelDraftDto?> GetNutritionLabelDraftAsync(Guid jobId) =>
            SendRawAsync<NutritionLabelDraftDto>(HttpMethod.Post, $"/nutrition-products/label-drafts/{jobId:D}");

        public Task<bool> ConfirmNutritionLabelDraftAsync(NutritionLabelDraftConfirmRequestDto request) =>
            SendRawSuccessAsync(HttpMethod.Post, $"/nutrition-products/label-drafts/{request.JobId:D}/confirm", new
            {
                request.Attempt, request.Name, request.Brand, request.UnitMode,
                request.BaseQuantity, request.Calories, request.Protein, request.Carbs,
                request.Fat, request.Sodium, request.Fiber, request.ConfirmUnknownUnit
            });

        public async Task<AiJobDto?> QueueNutritionLabelAsync(Guid productId, byte[] bytes, string fileName, string contentType)
        {
            try
            {
                using var form = new MultipartFormDataContent();
                var image = new ByteArrayContent(bytes);
                image.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
                form.Add(image, "image", ImageInputValidator.SafeFileName(fileName));
                using var request = new HttpRequestMessage(HttpMethod.Post,
                    $"/nutrition-products/{productId:D}/queue-label-with-image") { Content = form };
                AttachAuthHeader(request);
                using var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
                ThrowIfUnauthorized(response);
                if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > 128 * 1024) return null;
                return NotifyIfQueued(await response.Content.ReadFromJsonAsync<AiJobDto>(_jsonOpts));
            }
            catch (UpstreamUnauthorizedException) { throw; }
            catch (Exception ex)
            {
                _logger.LogError("Nutrition label queue 呼叫失敗，例外類型 {ExceptionType}", ex.GetType().Name);
                return null;
            }
        }

        public Task<NutritionTargetDto?> GetNutritionTargetsAsync() =>
            SendRawAsync<NutritionTargetDto>(HttpMethod.Post, "/nutrition-monitoring/targets/get");

        public Task<NutritionTargetDto?> SaveNutritionTargetsAsync(NutritionTargetDto request) =>
            SendRawAsync<NutritionTargetDto>(HttpMethod.Post, "/nutrition-monitoring/targets/save", request);

        public Task<IReadOnlyList<NutritionAlertDto>?> RefreshNutritionAlertsAsync(NutritionAlertRefreshDto request) =>
            SendRawAsync<IReadOnlyList<NutritionAlertDto>>(HttpMethod.Post, "/nutrition-monitoring/alerts/refresh", request);

        public Task<IReadOnlyList<NutritionAlertDto>?> ListNutritionAlertsAsync(NutritionAlertListDto request) =>
            SendRawAsync<IReadOnlyList<NutritionAlertDto>>(HttpMethod.Post, "/nutrition-monitoring/alerts/list", request);

        public Task<bool> ReadNutritionAlertAsync(Guid alertId) =>
            SendRawSuccessAsync(HttpMethod.Post, "/nutrition-monitoring/alerts/read", new { AlertId = alertId });

        public async Task<AiJobDto?> EnqueueHealthyRecipeAsync(HealthyRecipeQueueRequestDto request) =>
            NotifyIfQueued(await SendRawAsync<AiJobDto>(HttpMethod.Post, "/jobs/healthy-recipes/enqueue", request));

        public Task<UsageReportDto?> GetUsageReportAsync() =>
            SendRawAsync<UsageReportDto>(HttpMethod.Post, "/usage-report/aggregate");

    }
}
