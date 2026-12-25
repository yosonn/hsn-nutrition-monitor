using API_HSN_DDM.Dtos.Hsn;
using API_HSN_DDM.Interfaces;
using API_HSN_DDM.Models;
using API_HSN_DDM.Security;
using API_HSN_DDM.Services;
using HSN.Leftovers;
using Microsoft.AspNetCore.Http;

namespace API_HSN_DDM.EndPoints
{
    public class HsnEndPoints : IEndPoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            var group = app.MapGroup("hsn").WithTags("HSN 核心模組")
                .RequireAuthorization()
                .AddEndpointFilter<CurrentUserEndpointFilter>();

            // [AsParameters]：前端是 POST + query string、body 為空，
            // 不加會被 Minimal API 推論成必填 JSON body 而拋 BadHttpRequestException
            group.MapPost("/GetUserProfile", async (IHsnHttpServices svc, [AsParameters] EmployeeQueryDto dto) =>
            {
                if (string.IsNullOrWhiteSpace(dto.EmployeeId))
                    return Results.Json(new { status = 0, description = "Failed", results = (object?)null, error = "employeeId 不得為空" }, statusCode: 400);
                return Results.Ok(await svc.GetUserProfileAsync(dto.EmployeeId));
            });

            group.MapPost("/GetDietLogs", async (IHsnHttpServices svc, [AsParameters] DietLogQueryDto dto) =>
            {
                if (string.IsNullOrWhiteSpace(dto.EmployeeId))
                    return Results.Json(new { status = 0, description = "Failed", results = (object?)null, error = "employeeId 不得為空" }, statusCode: 400);
                return Results.Ok(await svc.GetDietLogsAsync(dto.EmployeeId, dto.TargetDate ?? DateTime.Today,
                    dto.LogId, dto.IncludePhotos ?? true));
            });

            group.MapPost("/GetDashboardSummary", async (IHsnHttpServices svc, [AsParameters] EmployeeQueryDto dto) =>
            {
                if (string.IsNullOrWhiteSpace(dto.EmployeeId))
                    return Results.Json(new { status = 0, description = "Failed", results = (object?)null, error = "employeeId 不得為空" }, statusCode: 400);
                return Results.Ok(await svc.GetDashboardSummaryAsync(dto.EmployeeId, dto.TargetDate ?? DateTime.Today));
            });

            // ===== AI =====
            group.MapPost("/ai/nutrition", async (IHsnHttpServices svc, NutritionUpdateDto dto) =>
                Results.Ok(await svc.UpdateRecipeNutritionAsync(dto))).RequireAuthorization("AdminOnly");

            group.MapPost("/ai/dish", async (IHsnHttpServices svc, RecipeDishCreateDto dto) =>
                Results.Ok(await svc.AddRecipeDishAsync(dto))).RequireAuthorization("AdminOnly");

            // ===== 新增 API =====
            // 前端一律用 POST + query string，同時保留 GET 讓既有呼叫端不受影響。
            group.MapGet("/GetDietLogHistory", GetDietLogHistory);
            group.MapPost("/GetDietLogHistory", GetDietLogHistory);

            group.MapGet("/GetDailyFeedback", GetDailyFeedback);
            group.MapPost("/GetDailyFeedback", GetDailyFeedback);

            group.MapPost("/EnsureUserExists", async (IHsnHttpServices svc, EnsureUserRequestDto dto) =>
            {
                if (string.IsNullOrWhiteSpace(dto.EmployeeId))
                    return Results.Json(new { status = 0, description = "Failed", results = (object?)null, error = "employeeId 不得為空" }, statusCode: 400);
                return Results.Ok(await svc.EnsureUserExistsAsync(dto));
            });

            group.MapDelete("/DeleteDietLog", async (IHsnHttpServices svc, int logId) =>
                Results.Ok(await svc.DeleteDietLogAsync(logId)));

            group.MapPut("/UpdateDietLog", async (IHsnHttpServices svc, UpdateDietLogRequestDto dto) =>
                Results.Ok(await svc.UpdateDietLogAsync(dto)));

            group.MapPost("/ApplyLeftover", async (
                IHsnHttpServices svc, CurrentUserAccessor current, LeftoverPhotoTicket tickets,
                NutritionAnalysisQueue analysis, HttpRequest request) =>
            {
                ApplyLeftoverRequestDto dto;
                byte[]? photoBytes = null;
                string? fileName = null;

                if (request.ContentType != null && request.ContentType.StartsWith("application/json", StringComparison.OrdinalIgnoreCase))
                {
                    // JSON body: support both "leftover*" and plain field names
                    var json = await System.Text.Json.JsonDocument.ParseAsync(request.Body);
                    var root = json.RootElement;
                    static int? GetInt(System.Text.Json.JsonElement el, string name)
                    {
                        if (el.TryGetProperty(name, out var p)) return p.ValueKind == System.Text.Json.JsonValueKind.String ? int.TryParse(p.GetString(), out var v) ? v : null : p.TryGetInt32(out var iv) ? iv : null;
                        return null;
                    }
                    static bool TryGetDec(System.Text.Json.JsonElement el, out decimal? value, params string[] names)
                    {
                        value = null;
                        foreach (var n in names)
                        {
                            if (!el.TryGetProperty(n, out var p)) continue;
                            if (p.ValueKind == System.Text.Json.JsonValueKind.Null) return true;
                            if (p.ValueKind == System.Text.Json.JsonValueKind.String)
                                return LeftoverInputPolicy.TryParseOptional(p.GetString(), out value);
                            if (p.ValueKind == System.Text.Json.JsonValueKind.Number
                                && p.TryGetDecimal(out var number) && number >= 0)
                            {
                                value = number;
                                return true;
                            }
                            return false;
                        }
                        return true;
                    }
                    static string? GetText(System.Text.Json.JsonElement el, string name) =>
                        el.TryGetProperty(name, out var value) && value.ValueKind != System.Text.Json.JsonValueKind.Null
                            ? value.ValueKind == System.Text.Json.JsonValueKind.String ? value.GetString() : "" : null;
                    var logId = GetInt(root, "logId") ?? GetInt(root, "LogId");
                    if (logId == null || logId <= 0)
                        return Results.Json(new { status = 0, description = "Failed", results = (object?)null, error = "logId 不得為空或無效" }, statusCode: 400);
                    if (!TryGetDec(root, out var calories, "leftoverCalories", "Calories", "calories")
                        || !TryGetDec(root, out var protein, "leftoverProtein", "Protein", "protein")
                        || !TryGetDec(root, out var carbs, "leftoverCarbs", "Carbs", "carbs")
                        || !TryGetDec(root, out var fat, "leftoverFat", "Fat", "fat")
                        || !TryGetDec(root, out var sodium, "leftoverSodium", "Sodium", "sodium")
                        || !TryGetDec(root, out var fiber, "leftoverFiber", "Fiber", "fiber")
                        || !TryGetDec(root, out var leftoverWeight, "leftoverWeight", "foodWeight", "LeftoverWeight"))
                        return Results.Json(new { status = 0, description = "Failed", results = (object?)null, error = "剩食重量與六項營養必須是 invariant 非負數值" }, statusCode: 400);
                    dto = new ApplyLeftoverRequestDto
                    {
                        LogId = logId.Value,
                        Calories = calories, Protein = protein, Carbs = carbs, Fat = fat,
                        Sodium = sodium, Fiber = fiber, LeftoverWeight = leftoverWeight,
                        BreakdownJson = GetText(root, "breakdownJson"),
                        ExpectedBreakdownVersion = GetText(root, "expectedBreakdownVersion")
                    };
                }
                else
                {
                    // A photo save reuses the comparison for these exact uploaded bytes.
                    var form = await request.ReadFormAsync();
                    var logIdStr = form["LogId"].ToString();
                    if (!int.TryParse(logIdStr, out var logId) || logId <= 0)
                        return Results.Json(new { status = 0, description = "Failed", results = (object?)null, error = "logId 不得為空或無效" }, statusCode: 400);

                    static string Field(IFormCollection form, string current, string legacy)
                    {
                        var value = form[current].ToString();
                        return string.IsNullOrWhiteSpace(value) ? form[legacy].ToString() : value;
                    }
                    if (!LeftoverInputPolicy.TryParseOptional(Field(form, "leftoverCalories", "Calories"), out var calories)
                        || !LeftoverInputPolicy.TryParseOptional(Field(form, "leftoverProtein", "Protein"), out var protein)
                        || !LeftoverInputPolicy.TryParseOptional(Field(form, "leftoverCarbs", "Carbs"), out var carbs)
                        || !LeftoverInputPolicy.TryParseOptional(Field(form, "leftoverFat", "Fat"), out var fat)
                        || !LeftoverInputPolicy.TryParseOptional(Field(form, "leftoverSodium", "Sodium"), out var sodium)
                        || !LeftoverInputPolicy.TryParseOptional(Field(form, "leftoverFiber", "Fiber"), out var fiber)
                        || !LeftoverInputPolicy.TryParseOptional(Field(form, "leftoverWeight", "foodWeight"), out var leftoverWeight))
                        return Results.Json(new { status = 0, description = "Failed", results = (object?)null, error = "剩食重量與六項營養必須是 invariant 非負數值" }, statusCode: 400);

                    dto = new ApplyLeftoverRequestDto
                    {
                        LogId = logId,
                        Calories = calories, Protein = protein, Carbs = carbs, Fat = fat,
                        Sodium = sodium, Fiber = fiber, LeftoverWeight = leftoverWeight,
                        BreakdownJson = form.ContainsKey("breakdownJson") ? form["breakdownJson"].ToString() : null,
                        ExpectedBreakdownVersion = form.ContainsKey("expectedBreakdownVersion") ? form["expectedBreakdownVersion"].ToString() : null
                    };
                    // 前端送出的欄位名是 image，GetFile 只比對名稱不會自動 fallback
                    var file = form.Files.GetFile("image") ?? form.Files.GetFile("Photo") ?? form.Files.FirstOrDefault();
                    if (file != null)
                    {
                        if (file.Length is <= 0 or > ImageInputValidator.MaxImageBytes)
                            return Results.Json(new { status = 0, description = "Failed", results = (object?)null, error = "剩食圖片無效或超過 12 MB" }, statusCode: 400);
                        using var ms = new MemoryStream();
                        await file.CopyToAsync(ms, request.HttpContext.RequestAborted);
                        photoBytes = ms.ToArray();
                        if (!ImageInputValidator.TryDetectContentType(photoBytes, out _))
                            return Results.Json(new { status = 0, description = "Failed", results = (object?)null, error = "剩食圖片內容格式無效" }, statusCode: 400);
                        if (current.UserId is not int userId
                            || !tickets.Matches(form["previewTicket"].ToString(), userId, logId, photoBytes))
                            return Results.Conflict(new { code = "leftover_preview_required", error = "請先比對這張餐後照片再儲存。" });
                        fileName = file.FileName;
                    }
                }
                if (dto.BreakdownJson is not null && LeftoverBreakdown.Read(dto.BreakdownJson) is null)
                    return Results.BadRequest(new { error = "剩食食材明細格式無效" });
                if (dto.ExpectedBreakdownVersion is { Length: not 64 })
                    return Results.BadRequest(new { error = "剩食明細版本無效" });
                return await WithLeftoverAnalysisAsync(await svc.ApplyLeftoverAsync(dto, photoBytes, fileName), analysis, current);
            }).DisableAntiforgery();

            group.MapDelete("/DeleteLeftover", async (IHsnHttpServices svc, NutritionAnalysisQueue analysis, CurrentUserAccessor current, int logId) =>
                await WithLeftoverAnalysisAsync(await svc.DeleteLeftoverAsync(logId), analysis, current));

            // ===== 0629 新增 =====
            group.MapGet("/GetDailyAnalysis", GetDailyAnalysis);
            group.MapPost("/GetDailyAnalysis", GetDailyAnalysis);

            group.MapPost("/UpdateUserProfile", async (IHsnHttpServices svc, UpdateUserProfileRequestDto dto) =>
            {
                if (string.IsNullOrWhiteSpace(dto.EmployeeId))
                    return Results.Json(new { status = 0, description = "Failed", results = (object?)null, error = "employeeId 不得為空" }, statusCode: 400);
                return Results.Ok(await svc.UpdateUserProfileAsync(dto));
            });

            group.MapGet("/GetHealthLeaflets", async (IHsnHttpServices svc) =>
                Results.Ok(await svc.GetHealthLeafletsAsync()));

            group.MapGet("/DownloadHealthLeaflet", async (IHsnHttpServices svc, string leafletId) =>
            {
                if (string.IsNullOrWhiteSpace(leafletId))
                    return Results.Json(new { status = 0, description = "Failed", results = (object?)null, error = "leafletId 不得為空" }, statusCode: 400);
                return Results.Ok(await svc.DownloadHealthLeafletAsync(leafletId));
            });
        }

        private static async Task<IResult> WithLeftoverAnalysisAsync(ResponseModel<LeftoverSaveResponseDto>? result,
            NutritionAnalysisQueue analysis, CurrentUserAccessor current)
        {
            if (result?.Status == ResponseStatus.Success &&
                result.Results?.FirstOrDefault() is { LogId: > 0, RecordDate: DateTime date, OwnerUserId: int owner } saved &&
                current.UserId == owner && current.Username is { Length: > 0 } username)
            {
                // Reusing the current revision also covers a retry after the save committed but before enqueue completed.
                saved.MealAnalysisQueued = await analysis.QueueSavedMealAsync(saved.LogId, date, username, reuseCurrent: true);
            }
            return Results.Ok(result);
        }

        // 以下處理常式同時掛在 GET 與 POST 上，兩個動詞共用同一份邏輯
        // pageSize 的單位是「天」不是「餐」：前端的歷史頁一次要一整年的日卡，
        // 沿用 10 的話畫面只會出現最近 10 天。上游上限是 100。
        private static async Task<IResult> GetDietLogHistory(
            IHsnHttpServices svc,
            string employeeId,
            int daysBack = 7,
            int pageNumber = 1,
            int pageSize = 100)
        {
            if (string.IsNullOrWhiteSpace(employeeId))
                return Results.Json(new { status = 0, description = "Failed", results = (object?)null, error = "employeeId 不得為空" }, statusCode: 400);
            return Results.Ok(await svc.GetDietLogHistoryAsync(employeeId, daysBack, pageNumber, pageSize));
        }

        private static async Task<IResult> GetDailyFeedback(IHsnHttpServices svc, string employeeId, DateTime targetDate)
        {
            if (string.IsNullOrWhiteSpace(employeeId))
                return Results.Json(new { status = 0, description = "Failed", results = (object?)null, error = "employeeId 不得為空" }, statusCode: 400);
            return Results.Ok(await svc.GetDailyFeedbackAsync(employeeId, targetDate));
        }

        private static async Task<IResult> GetDailyAnalysis(IHsnHttpServices svc, string employeeId, DateTime targetDate)
        {
            if (string.IsNullOrWhiteSpace(employeeId))
                return Results.Json(new { status = 0, description = "Failed", results = (object?)null, error = "employeeId 不得為空" }, statusCode: 400);
            return Results.Ok(await svc.GetDailyAnalysisAsync(employeeId, targetDate));
        }
    }
}
