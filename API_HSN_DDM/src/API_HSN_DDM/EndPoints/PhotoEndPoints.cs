using API_HSN_DDM.Dtos.Gpu;
using API_HSN_DDM.Contracts;
using API_HSN_DDM.Interfaces;
using API_HSN_DDM.Security;
using API_HSN_DDM.Services;
using API_HSN_DDM.Models;
using HSN.FoodSafety;
using Microsoft.AspNetCore.Mvc;

namespace API_HSN_DDM.EndPoints
{
    public class PhotoEndPoints : IEndPoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            var group = app.MapGroup("photo").WithTags("照片與智慧辨識 (Photo/VLM)")
                .RequireAuthorization()
                .AddEndpointFilter<CurrentUserEndpointFilter>();

            group.MapPost("/PreviewLeftover", LeftoverPhotoPreview.HandleAsync).DisableAntiforgery();

            group.MapPost("/RecognizeFood", async (
                [FromServices] IImageRecognitionProvider provider,
                [FromServices] MealNutritionEstimator estimator,
                [FromServices] IHsnHttpServices hsnSvc,
                [FromServices] NutritionAnalysisQueue queue,
                ILogger<PhotoEndPoints> logger,
                IFormFile image,
                [FromQuery] string employeeId,
                [FromQuery] string? mealType,
                [FromQuery] DateTime? recordDate,
                [FromQuery] bool autoSave = true,
                [FromQuery] bool includeNutrition = true,
                [FromQuery] int topK = 3,
                [FromQuery] double confidenceThreshold = 0.7,
                CancellationToken cancellationToken = default) =>
            {
                if (image is null || image.Length == 0)
                    return PhotoResult.InvalidImage("image 不得為空");
                if (image.Length > 12 * 1024 * 1024)
                    return PhotoResult.InvalidImage("圖片不可超過 12 MB");
                var allowedTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                    { "image/jpeg", "image/png", "image/webp" };
                var contentType = image.ContentType ?? "";
                if (!allowedTypes.Contains(contentType))
                    return PhotoResult.InvalidImage("僅支援 JPG、PNG、WebP");
                if (string.IsNullOrWhiteSpace(employeeId))
                    return PhotoResult.InvalidImage("employeeId 不得為空");

                await using var stream = image.OpenReadStream();
                using var memory = new MemoryStream();
                await stream.CopyToAsync(memory, cancellationToken);
                var imageBytes = memory.ToArray();
                if (!ImageInputValidator.IsSupportedImage(imageBytes, contentType))
                    return PhotoResult.InvalidImage("圖片內容與宣告格式不符");
                var safeFileName = ImageInputValidator.SafeFileName(image.FileName);
                ImageRecognitionResult recognition;
                try
                {
                    recognition = await provider.RecognizeAsync(new ImageInput
                    {
                        Bytes = imageBytes,
                        FileName = safeFileName,
                        ContentType = contentType
                    }, cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (ImageRecognitionException ex)
                {
                    logger.LogWarning("Food recognition failed: {Reason}", ex.Failure);
                    return PhotoResult.Fail(ex);
                }
                catch (Exception ex)
                {
                    logger.LogWarning("Food recognition request could not be processed: {ErrorType}", ex.GetType().Name);
                    return PhotoResult.Fail(new ImageRecognitionException(
                        ImageRecognitionFailure.UpstreamError, "AI 辨識服務回應無法處理"));
                }

                var ingredients = string.Join("、", recognition.Ingredients);
                var conflicts = hsnSvc.CheckFoodSafetyAsync(new FoodSafetyCheck(recognition.FoodName, ingredients));
                var estimateNutrition = includeNutrition || autoSave;
                // A photo without a usable portion can identify the food, including a sealed package.
                // Only use the observed or entered serving weight for a photo-based estimate.
                var estimate = estimateNutrition && recognition.FoodWeightG is > 0
                    ? await estimator.EstimateAsync(recognition.FoodName, ingredients,
                        recognition.FoodWeightG, cancellationToken, isPhotoPrediction: true)
                    : null;
                var weight = estimate?.Weight ?? recognition.FoodWeightG;
                var nutrition = estimateNutrition ? recognition.Nutrition : new NutritionValues();
                if (estimate is not null)
                    nutrition = MealNutritionEstimator.Merge(estimate.Values, nutrition,
                        includeSodium: estimate.Note != MealNutritionEstimator.UncertainAnchovySodiumNote);
                var response = ToResponse(recognition, nutrition, weight,
                    estimate?.Source ?? (MealNutritionEstimator.HasAny(nutrition) ? MealNutritionEstimator.EstimateLabel : null),
                    estimate?.Note);
                var foodConflicts = await conflicts;

                // autoSave=false 時只回辨識結果，由前端確認後再自行呼叫儲存
                if (autoSave)
                {
                    var gpuResultJson = System.Text.Json.JsonSerializer.Serialize(response.Data);
                    var warnings = recognition.Warnings;
                    if (estimate?.Note is { } note) warnings = warnings.Take(9).Append(note).ToArray();
                    var saved = await hsnSvc.SaveMealPhotoAsync(
                        imageBytes, safeFileName, employeeId, mealType, recordDate, gpuResultJson,
                        calories: nutrition.CaloriesKcal,
                        protein: nutrition.ProteinG,
                        carbs: nutrition.CarbsG,
                        fat: nutrition.FatG,
                        sodium: nutrition.SodiumMg,
                        fiber: nutrition.FiberG,
                        confidence: recognition.Confidence,
                        warningsJson: System.Text.Json.JsonSerializer.Serialize(warnings),
                        needsManualReview: recognition.NeedsManualReview,
                        mealName: recognition.FoodName,
                        ingredients: string.Join("、", recognition.Ingredients),
                        foodWeight: weight,
                        estimatedNutrients: MealNutritionEstimator.Fill(new(), nutrition).EstimatedMask);
                    if (saved is null || saved.Status != ResponseStatus.Success)
                        return PhotoResult.SaveFailed();
                    if (saved.Results?.FirstOrDefault()?.LogId is int logId)
                        await queue.QueueSavedMealAsync(logId, recordDate ?? DateTime.Today, employeeId);
                }

                if (response.Data is not null) response.Data.FoodConflicts = foodConflicts;
                return Results.Ok(response);
            })
            .DisableAntiforgery()
            .Produces<GpuRecognizeResponseDto>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status415UnsupportedMediaType)
            .Produces(StatusCodes.Status422UnprocessableEntity)
            .Produces(StatusCodes.Status502BadGateway)
            .Produces(StatusCodes.Status503ServiceUnavailable)
            .Produces(StatusCodes.Status504GatewayTimeout);

            // 辨識時用 autoSave=false 的流程，使用者確認／修改後由這支落資料。
            // 欄位名沿用前端送出的名稱（image / mealName / …），IFormCollection 的索引不分大小寫。
            group.MapPost("/SaveMeal", async (
                [FromServices] IHsnHttpServices svc,
                [FromServices] MealNutritionEstimator estimator,
                [FromServices] NutritionAnalysisQueue queue,
                HttpRequest request,
                [FromQuery] string employeeId,
                [FromQuery] string? mealType,
                [FromQuery] DateTime? recordDate) =>
            {
                if (string.IsNullOrWhiteSpace(employeeId))
                    return SaveMealResult.Fail("employeeId 不得為空");

                if (!request.HasFormContentType)
                    return SaveMealResult.Fail("需以 multipart/form-data 上傳");

                var form = await request.ReadFormAsync();
                Guid? submissionId = null;
                if (form.TryGetValue("submissionId", out var submission))
                {
                    if (!Guid.TryParseExact(submission.ToString(), "D", out var draft) || draft == Guid.Empty)
                        return SaveMealResult.Fail("儲存識別碼無效");
                    submissionId = draft;
                }
                var file = form.Files.GetFile("image") ?? form.Files.GetFile("Photo") ?? form.Files.FirstOrDefault();
                if (file is null || file.Length == 0)
                    return SaveMealResult.Fail("image 不得為空");
                if (file.Length > ImageInputValidator.MaxImageBytes)
                    return SaveMealResult.Fail("圖片超過 12 MB");

                using var ms = new MemoryStream();
                await file.CopyToAsync(ms);
                var imageBytes = ms.ToArray();
                if (!ImageInputValidator.TryDetectContentType(imageBytes, out _))
                    return SaveMealResult.Fail("圖片內容不是支援的 JPEG、PNG 或 WebP");

                var gpuResultJson = form["gpuResultJson"].ToString();
                if (!MealSaveInputPolicy.IsValidGpuResultJson(gpuResultJson))
                    return SaveMealResult.Fail("GPU 辨識結果必須是 1 MB 內的 JSON object");
                if (!MealSaveInputPolicy.TryParseOptionalNonNegative(form["foodWeight"].ToString(), out var foodWeight))
                    return SaveMealResult.Fail("食物重量必須是非負有限數值");
                var keepWeightUnknown = form.ContainsKey("foodWeight") && foodWeight is null;

                decimal? calories = null, protein = null, carbs = null, fat = null, sodium = null, fiber = null;
                decimal? confidence = null;
                var warningsJson = "[]";
                var needsManualReview = true;
                var mealName = NullIfBlank(form["mealName"].ToString());
                var ingredients = NullIfBlank(form["ingredients"].ToString());
                GpuFoodAnalysisDto? analysis = null;
                List<string>? warnings = null;
                if (!string.IsNullOrWhiteSpace(gpuResultJson))
                {
                    try
                    {
                        var data = System.Text.Json.JsonSerializer.Deserialize<GpuFoodDataDto>(
                            gpuResultJson,
                            new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                        analysis = data?.Analysis;
                        confidence = data?.Confidence;
                        warnings = data?.Warnings;
                        if (!MealSaveInputPolicy.TryNormalizeReviewMetadata(confidence, warnings, out warningsJson))
                            return SaveMealResult.Fail("辨識審查資訊格式無效");
                        needsManualReview = data?.NeedsManualReview ?? true;
                        if (!keepWeightUnknown) foodWeight ??= analysis?.FoodWeight;
                        mealName ??= analysis?.FoodName;
                    }
                    catch (System.Text.Json.JsonException)
                    {
                        return SaveMealResult.Fail("辨識結果格式無效");
                    }
                }

                // 舊客戶端仍可只送辨識結果。確認值獨立儲存，保留原始辨識 JSON 作稽核。
                if (form.TryGetValue("confirmedNutrition", out var confirmed))
                {
                    if (confirmed.Count != 1 || confirmed[0]?.Length is not (> 0 and <= 4096))
                        return SaveMealResult.Fail("確認營養值格式無效");
                    try
                    {
                        var n = System.Text.Json.JsonSerializer.Deserialize<GpuNutritionDto>(confirmed[0]!,
                            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
                        if (n is null || !MealSaveInputPolicy.TryParseOptionalNonNegative(n.Calories, out calories)
                            || !MealSaveInputPolicy.TryParseOptionalNonNegative(n.Protein, out protein)
                            || !MealSaveInputPolicy.TryParseOptionalNonNegative(n.Carbs, out carbs)
                            || !MealSaveInputPolicy.TryParseOptionalNonNegative(n.Fat, out fat)
                            || !MealSaveInputPolicy.TryParseOptionalNonNegative(n.Sodium, out sodium)
                            || !MealSaveInputPolicy.TryParseOptionalNonNegative(n.Fiber, out fiber))
                            return SaveMealResult.Fail("確認營養值須為非負數字或空白");
                    }
                    catch (System.Text.Json.JsonException) { return SaveMealResult.Fail("確認營養值格式無效"); }
                }

                var estimated = new NutritionValues();
                string? estimateNote = null;
                if (analysis is not null && !keepWeightUnknown &&
                    (calories is null || protein is null || carbs is null || fat is null || sodium is null || fiber is null))
                {
                    if (!TryReadNutrition(analysis.Nutrition, out var original))
                        return SaveMealResult.Fail("營養值必須是非負有限數值");
                    var nameChanged = !string.Equals(mealName?.Trim(), analysis.FoodName?.Trim(), StringComparison.Ordinal);
                    var ingredientsChanged = form.ContainsKey("ingredients") &&
                        !(ingredients ?? "").Split(['、', '，', ',', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                            .ToHashSet(StringComparer.Ordinal).SetEquals(analysis.Ingredients ?? []);
                    var sameFood = !nameChanged && !ingredientsChanged;
                    if (sameFood && MealNutritionEstimator.HasAny(original) &&
                        (foodWeight == analysis.FoodWeight || (foodWeight is > 0 and <= 3000 && analysis.FoodWeight is > 0 and <= 3000)))
                    {
                        estimated = foodWeight == analysis.FoodWeight ? original : Scale(original, foodWeight!.Value / analysis.FoodWeight!.Value);
                        estimateNote = analysis.Nutrition?.Note switch
                        {
                            MealNutritionEstimator.UnidentifiedPancakeDrinkNote => MealNutritionEstimator.UnidentifiedPancakeDrinkNote,
                            MealNutritionEstimator.UncertainAnchovySodiumNote when sodium is null => MealNutritionEstimator.UncertainAnchovySodiumNote,
                            _ => null
                        };
                    }
                    else if (foodWeight is > 0)
                    {
                        var estimate = await estimator.EstimateAsync(mealName, ingredients, foodWeight,
                            request.HttpContext.RequestAborted, isPhotoPrediction: sameFood);
                        estimated = estimate.Values;
                        if (estimate.Note != MealNutritionEstimator.UncertainAnchovySodiumNote || sodium is null)
                            estimateNote = estimate.Note;
                        foodWeight ??= estimate.Weight;
                    }
                }
                var (final, mask) = MealNutritionEstimator.Fill(new NutritionValues
                {
                    CaloriesKcal = calories, ProteinG = protein, CarbsG = carbs, FatG = fat, SodiumMg = sodium, FiberG = fiber
                }, estimated);
                if (mask != 0)
                {
                    var estimateWarnings = (warnings ?? []).Take(estimateNote is null ? 9 : 8).Append(MealNutritionEstimator.EstimateLabel);
                    if (estimateNote is not null) estimateWarnings = estimateWarnings.Append(estimateNote);
                    if (!MealSaveInputPolicy.TryNormalizeReviewMetadata(confidence, estimateWarnings, out warningsJson))
                        return SaveMealResult.Fail("辨識審查資訊格式無效");
                    needsManualReview = true;
                }

                var safeFileName = ImageInputValidator.SafeFileName(file.FileName);
                var result = await svc.SaveMealPhotoAsync(
                    imageBytes, safeFileName, employeeId, mealType, recordDate,
                    gpuResultJson ?? string.Empty,
                    final.CaloriesKcal, final.ProteinG, final.CarbsG, final.FatG, final.SodiumMg, final.FiberG,
                    confidence, warningsJson, needsManualReview,
                    mealName: mealName,
                    ingredients: ingredients,
                    portion: NullIfBlank(form["portion"].ToString()),
                    notes: NullIfBlank(form["notes"].ToString()),
                    foodWeight: foodWeight,
                    estimatedNutrients: mask,
                    submissionId: submissionId);

                if (result?.Status == ResponseStatus.Success && result.Results?.FirstOrDefault() is { LogId: int logId } saved)
                    saved.MealAnalysisQueued = await queue.QueueSavedMealAsync(logId, saved.RecordDate ?? recordDate ?? DateTime.Today,
                        employeeId, reuseCurrent: submissionId.HasValue);

                return result is null
                    ? SaveMealResult.Fail("儲存失敗", 500)
                    : Results.Ok(result);
            })
            .DisableAntiforgery()
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized);

            group.MapPost("/EstimateSavedMeal", async (
                IHsnHttpServices svc, MealNutritionEstimator estimator, [FromQuery] int logId, CancellationToken token) =>
            {
                var input = (await svc.GetMealNutritionInputAsync(logId))?.Results?.FirstOrDefault();
                if (input is null || string.IsNullOrWhiteSpace(input.MealName)) return Results.NotFound();
                var estimate = await estimator.EstimateAsync(input.MealName, input.Ingredients, input.FoodWeight, token,
                    isPhotoPrediction: input.IsSodiumUncertain);
                if (input.IsSodiumUncertain)
                    estimate = estimate with { Values = MealNutritionEstimator.Merge(estimate.Values, new(), includeSodium: false) };
                if (!MealNutritionEstimator.HasAny(estimate.Values)) return Results.NoContent();
                var response = await svc.FillMealNutritionEstimateAsync(logId, input, estimate);
                return response?.Status == ResponseStatus.Success ? Results.Ok(response) : Results.Conflict();
            });

            group.MapPost("/GetPhotosByLog", async (
                [FromServices] IHsnHttpServices svc,
                [FromQuery] string logId) =>
                Results.Ok(await svc.GetPhotosByLogAsync(logId)));

            group.MapPost("/GetPhotoById", async (
                [FromServices] IHsnHttpServices svc,
                [FromQuery] string photoId) =>
                Results.Ok(await svc.GetPhotoByIdAsync(photoId)));
        }

        /// <summary>
        /// 把 GPU 的扁平中文鍵結果轉成前端的 {status, description, data} 外殼。
        /// 營養值輸出成字串（前端以正規表示式解析），並用 InvariantCulture 避免
        /// 在中文系統上跑出全形或千分位字元讓前端解析失敗。
        /// </summary>
        private static GpuRecognizeResponseDto ToResponse(ImageRecognitionResult result, NutritionValues nutrition,
            decimal? weight, string? reference, string? nutritionNote) => new()
        {
            Status = 1,
            Description = "Success",
            Data = new GpuFoodDataDto
            {
                FoodName = result.FoodName,
                Confidence = result.Confidence,
                Warnings = result.Warnings.ToList(),
                NeedsManualReview = result.NeedsManualReview,
                Analysis = new GpuFoodAnalysisDto
                {
                    FoodName = result.FoodName,
                    Ingredients = result.Ingredients.ToList(),
                    FoodWeight = weight,
                    NutritionReference = reference,
                    Nutrition = new GpuNutritionDto
                    {
                        Calories = Num(nutrition.CaloriesKcal),
                        Protein = Num(nutrition.ProteinG),
                        Carbs = Num(nutrition.CarbsG),
                        Fat = Num(nutrition.FatG),
                        Sodium = Num(nutrition.SodiumMg),
                        Fiber = Num(nutrition.FiberG),
                        Note = nutritionNote
                    }
                }
            }
        };

        private static bool TryReadNutrition(GpuNutritionDto? values, out NutritionValues result)
        {
            result = new();
            if (!MealSaveInputPolicy.TryParseNutrition(values?.Calories, out var energy)
                || !MealSaveInputPolicy.TryParseNutrition(values?.Protein, out var protein)
                || !MealSaveInputPolicy.TryParseNutrition(values?.Carbs, out var carbs)
                || !MealSaveInputPolicy.TryParseNutrition(values?.Fat, out var fat)
                || !MealSaveInputPolicy.TryParseNutrition(values?.Sodium, out var sodium)
                || !MealSaveInputPolicy.TryParseNutrition(values?.Fiber, out var fiber)) return false;
            result = new NutritionValues
            {
                CaloriesKcal = energy, ProteinG = protein, CarbsG = carbs, FatG = fat, SodiumMg = sodium, FiberG = fiber
            };
            return true;
        }

        private static NutritionValues Scale(NutritionValues values, decimal ratio)
        {
            decimal? Apply(decimal? value) => value.HasValue ? Math.Round(value.Value * ratio, 2, MidpointRounding.AwayFromZero) : null;
            return new NutritionValues
            {
                CaloriesKcal = Apply(values.CaloriesKcal), ProteinG = Apply(values.ProteinG), CarbsG = Apply(values.CarbsG),
                FatG = Apply(values.FatG), SodiumMg = Apply(values.SodiumMg), FiberG = Apply(values.FiberG)
            };
        }

        private static string? Num(decimal? v) =>
            v?.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

        private static string? NullIfBlank(string? s) =>
            string.IsNullOrWhiteSpace(s) ? null : s;

    }

    file static class SaveMealResult
    {
        public static IResult Fail(string error, int statusCode = 400) =>
            Results.Json(new { status = 0, description = "Failed", results = (object?)null, error }, statusCode: statusCode);
    }

    file static class PhotoResult
    {
        public static IResult InvalidImage(string error) =>
            Results.Json(new { status = 0, description = "Failed", results = (object?)null, error }, statusCode: 400);

        public static IResult SaveFailed() =>
            Results.Json(new { status = 0, description = "Failed", results = (object?)null, error = "辨識成功但儲存失敗" }, statusCode: 502);

        public static IResult Fail(ImageRecognitionException exception)
        {
            var statusCode = ImageRecognitionErrorMapping.ToHttpStatus(exception.Failure);

            return Results.Json(
                new
                {
                    status = 0,
                    description = "Failed",
                    results = (object?)null,
                    error = exception.Message
                },
                statusCode: statusCode);
        }
    }
}
