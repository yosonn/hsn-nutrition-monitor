using System.Text.Json;
using System.Globalization;
using Microsoft.AspNetCore.Components;
using MudBlazor;
using WEB_HSN.Dtos.Hsn;
using WEB_HSN.Interfaces.Hsn;

namespace WEB_HSN.Services.Hsn;

public enum RecognitionStatus
{
    Idle,        // 尚未上傳
    Analyzing,   // AI 辨識中（第一張畫面）
    ReadyToEdit, // 辨識完成，待使用者補充並儲存（第二張畫面）
    Saving,      // 儲存中
    Success,     // 已儲存
    Error        // 辨識/儲存失敗
}

/// <summary>
/// 拍照辨識的「跨頁面狀態保存器」。註冊為 Scoped → 生命週期等同使用者的 SignalR 連線（circuit），
/// 不會因為換頁、元件被銷毀而中斷。辨識/儲存在此以背景方式執行，
/// Recognition 元件只訂閱 <see cref="OnChange"/> 並依 <see cref="Status"/> 渲染。
/// 如此即可達成：辨識途中離開頁面 → 在他處操作 → 辨識完成後回到頁面仍可繼續補充資訊。
/// </summary>
public class FoodRecognitionState : IDisposable
{
    private readonly IHsnService _hsn;
    private readonly ISnackbar _snackbar;
    private readonly NavigationManager _nav;

    /// <summary>標記目前最新的操作；背景工作完成時若 id 已過期（被重拍/新上傳取代）則不套用結果。</summary>
    private int _requestId;
    private Guid _submissionId;
    private CancellationTokenSource? _recognitionCancellation;

    private byte[]? _imageBytes;
    private string _imageFileName = "food.jpg";

    /// <summary>辨識完成的常駐通知；使用者進入拍照頁時主動關閉。</summary>
    private Snackbar? _readySnackbar;

    public FoodRecognitionState(IHsnService hsn, ISnackbar snackbar, NavigationManager nav)
    {
        _hsn = hsn;
        _snackbar = snackbar;
        _nav = nav;
    }

    public RecognitionStatus Status { get; private set; } = RecognitionStatus.Idle;
    public string ErrorMessage { get; private set; } = "";
    public string PreviewImage { get; private set; } = "";
    public GpuRecognizeResultDto? Result { get; private set; }
    public int? SavedLogId { get; private set; }
    public bool? MealAnalysisQueued { get; private set; }
    public bool AlreadySaved { get; private set; }
    public bool IsTransferred { get; private set; }

    // 使用者可編輯欄位（公開可雙向繫結，編輯內容隨服務存活而保留）
    public DateTime? RecordDate { get; set; } = DateTime.Today;
    public string MealType { get; set; } = "";
    // Bind the editable labels separately. Safety checks and save requests use the
    // original terms for unchanged ingredients, even after a neighbouring edit.
    private string _sourceMealName = "";
    private string _sourceIngredients = "";
    public string DisplayMealName { get; set; } = "";
    public string DisplayIngredients { get; set; } = "";
    public string MealName
    {
        get => TaiwanFoodDisplay.Restore(_sourceMealName, DisplayMealName);
        set { _sourceMealName = value; DisplayMealName = TaiwanFoodDisplay.Text(value); }
    }
    public string Ingredients
    {
        get => TaiwanFoodDisplay.Restore(_sourceIngredients, DisplayIngredients);
        set { _sourceIngredients = value; DisplayIngredients = TaiwanFoodDisplay.Text(value); }
    }
    public string Portion { get; set; } = "1 份";
    public string Notes { get; set; } = "";
    public decimal? FoodWeight { get; set; }
    public decimal? Calories { get; set; }
    public decimal? Protein { get; set; }
    public decimal? Carbs { get; set; }
    public decimal? Fat { get; set; }
    public decimal? Sodium { get; set; }
    public decimal? Fiber { get; set; }

    /// <summary>辨識或儲存進行中（用來鎖按鈕/顯示載入）。</summary>
    public bool IsBusy => Status is RecognitionStatus.Analyzing or RecognitionStatus.Saving;

    public event Action? OnChange;
    private void Notify() => OnChange?.Invoke();

    /// <summary>顯示用熱量（沿用原頁面解析邏輯：取數字，區間則取平均）。</summary>
    public string CaloriesDisplay
    {
        get
        {
            return Calories?.ToString("0.##", CultureInfo.InvariantCulture) ?? PreviewValue(Result?.Data?.Analysis?.Nutrition?.Calories) ?? "--";
        }
    }

    public string? PreviewValue(string? value)
    {
        var source = Result?.Data?.Analysis;
        if (source?.NutritionReference is null || FoodDescriptionChanged) return null;
        var number = ParseNutrition(value);
        if (number is null || FoodWeight is not > 0) return null;
        var scale = source.FoodWeight is > 0 && FoodWeight is > 0 ? FoodWeight.Value / source.FoodWeight.Value : 1m;
        return $"約 {number.Value * scale:0.##}";
    }

    public bool FoodDescriptionChanged
    {
        get
        {
            var source = Result?.Data?.Analysis;
            return source is not null && (source.FoodName?.Trim() != MealName.Trim()
                || !Ingredients.Split(['、', '，', ',', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .ToHashSet(StringComparer.Ordinal).SetEquals(source.Ingredients ?? []));
        }
    }

    /// <summary>開始背景辨識；立即返回，辨識在 circuit 範圍內持續執行，不受換頁影響。</summary>
    public void StartRecognition(byte[] imageBytes, string fileName, string previewImage, string employeeId, string mealType,
        byte[]? visionBytes = null)
    {
        IsTransferred = false;
        var id = ++_requestId;
        CancelRecognition();
        var cancellation = new CancellationTokenSource();
        _recognitionCancellation = cancellation;
        _submissionId = Guid.NewGuid();
        _imageBytes = imageBytes;
        _imageFileName = fileName;
        PreviewImage = previewImage;
        Result = null;
        ErrorMessage = "";
        MealType = mealType;
        RecordDate = DateTime.Today;
        Portion = "1 份";
        Notes = "";
        FoodWeight = null;
        LoadNutrition(null);
        Status = RecognitionStatus.Analyzing;
        Notify();

        _ = RunRecognitionAsync(id, imageBytes, visionBytes, fileName, employeeId, mealType, cancellation);
    }

    internal void UseExpoResult(ExpoPickup.Receipt receipt, string mealType)
    {
        if (Status is not (RecognitionStatus.Idle or RecognitionStatus.Error)) return;
        Reset();
        _submissionId=Guid.NewGuid();
        _imageBytes=receipt.Photo;
        _imageFileName="expo-meal.jpg";
        PreviewImage="data:image/jpeg;base64,"+Convert.ToBase64String(_imageBytes);
        MealType=mealType;
        IsTransferred=true;
        Review(new GpuRecognizeResultDto { Status=1, Data=receipt.Data, Description="Success" });
        Notify();
    }

    private void Review(GpuRecognizeResultDto result)
    {
        Result = result;
        var analysis = result.Data?.Analysis;
        MealName = analysis?.FoodName ?? result.Data?.FoodName ?? "";
        Ingredients = analysis?.Ingredients?.Any() == true ? string.Join(", ", analysis.Ingredients) : "";
        FoodWeight = analysis?.FoodWeight;
        LoadNutrition(analysis?.NutritionReference is null ? analysis?.Nutrition : null);
        Status = RecognitionStatus.ReadyToEdit;
    }

    private async Task RunRecognitionAsync(int id, byte[] imageBytes, byte[]? original, string fileName, string employeeId,
        string mealType, CancellationTokenSource cancellation)
    {
        try
        {
            var date = DateTime.Today;
            var result = await _hsn.RecognizeFoodAsync(original ?? imageBytes, fileName, employeeId, mealType, date,
                cancellationToken: cancellation.Token);
            if (id == _requestId && original is not null && result?.UnreadableImage == true)
            {
                var prepared = await _hsn.RecognizeFoodAsync(imageBytes, fileName, employeeId, mealType, date,
                    cancellationToken: cancellation.Token);
                if (prepared is { Status: 1, Data: not null }) result = prepared;
            }
            if (id != _requestId) return; // 已被新的上傳/重拍取代

            if (result?.Status != 1 || result.Data is null)
            {
                Status = RecognitionStatus.Error;
                ErrorMessage = result?.UserMessage ?? "辨識失敗，請重試。";
            }
            else
            {
                Review(result);
                // 可點擊的通知：在其他頁面收到時，點一下即跳回拍照頁繼續補充
                // 顯示時間/淡出/位置等皆套用全域 Snackbar 預設（Program.cs）；此處僅加上點擊跳回拍照頁
                var destination = _nav.ToBaseRelativePath(_nav.Uri).Split('?', '#')[0].TrimEnd('/');
                if (!destination.Equals("recognition", StringComparison.OrdinalIgnoreCase))
                {
                    _readySnackbar = _snackbar.Add("辨識完成，返回餐點確認", Severity.Success, config =>
                    {
                        config.OnClick = _ =>
                        {
                            _nav.NavigateTo("/recognition");
                            return Task.CompletedTask;
                        };
                    });
                }
            }
        }
        catch (Exception)
        {
            if (id != _requestId) return;
            Status = RecognitionStatus.Error;
            ErrorMessage = "辨識暫時無法完成，請重試。";
        }
        finally
        {
            if (ReferenceEquals(_recognitionCancellation, cancellation)) _recognitionCancellation = null;
            cancellation.Dispose();
            if (id == _requestId) Notify();
        }
    }

    /// <summary>開始背景儲存；同樣不受換頁影響，完成後跳通知。</summary>
    public void StartSave(string employeeId, string? userName)
    {
        if (Status != RecognitionStatus.ReadyToEdit || _imageBytes is null) return;
        var id = ++_requestId;
        Status = RecognitionStatus.Saving;
        ErrorMessage = "";
        Notify();

        _ = RunSaveAsync(id, employeeId, userName, _submissionId);
    }

    private async Task RunSaveAsync(int id, string employeeId, string? userName, Guid submissionId)
    {
        try
        {
            await _hsn.EnsureUserExistsAsync(employeeId, userName);
            if (id != _requestId) return;

            // GPU 結果保留原貌作為稽核紀錄；使用者編輯後的內容以獨立欄位送出
            var gpuResultJson = Result?.Data is { } data
                ? JsonSerializer.Serialize(new { data.FoodName, data.Region, data.Confidence, data.Warnings,
                    data.NeedsManualReview, data.Analysis, data.AgentReport })
                : "";

            var saved = await _hsn.SaveMealAsync(
                _imageBytes!, _imageFileName,
                employeeId, MealType, RecordDate, gpuResultJson,
                foodWeight: FoodWeight,
                mealName: MealName,
                ingredients: Ingredients,
                portion: Portion,
                notes: Notes,
                confirmedNutrition: new GpuNutritionDto
                {
                    Calories = NutritionValue(Calories), Protein = NutritionValue(Protein), Carbs = NutritionValue(Carbs),
                    Fat = NutritionValue(Fat), Sodium = NutritionValue(Sodium), Fiber = NutritionValue(Fiber)
                },
                submissionId: submissionId);

            if (id != _requestId) return;

            if (saved.Receipt is { } receipt)
            {
                SavedLogId = receipt.LogId;
                MealAnalysisQueued = receipt.MealAnalysisQueued;
                RecordDate = receipt.RecordDate ?? RecordDate;
                AlreadySaved = receipt.AlreadySaved;
                Status = RecognitionStatus.Success;
            }
            else
            {
                Status = RecognitionStatus.ReadyToEdit; // 退回表單讓使用者重試
                ErrorMessage = $"儲存失敗：{saved.Error}";
            }
        }
        catch (Exception)
        {
            if (id != _requestId) return;
            Status = RecognitionStatus.ReadyToEdit;
            ErrorMessage = "儲存失敗，請再按一次儲存。";
        }
        finally
        {
            if (id == _requestId) Notify();
        }
    }

    /// <summary>清空狀態（取消重拍／繼續拍下一道）；bump id 以作廢任何尚在進行的背景結果。</summary>
    public void Reset()
    {
        IsTransferred = false;
        _requestId++;
        CancelRecognition();
        Status = RecognitionStatus.Idle;
        Result = null;
        SavedLogId = null;
        MealAnalysisQueued = null;
        AlreadySaved = false;
        _imageBytes = null;
        _imageFileName = "food.jpg";
        PreviewImage = "";
        ErrorMessage = "";
        MealName = "";
        Ingredients = "";
        Notes = "";
        Portion = "1 份";
        FoodWeight = null;
        LoadNutrition(null);
        RecordDate = DateTime.Today;
        Notify();
    }

    private void CancelRecognition()
    {
        var pending = _recognitionCancellation;
        _recognitionCancellation = null;
        pending?.Cancel();
    }

    public void Dispose()
    {
        _requestId++;
        CancelRecognition();
    }

    private void LoadNutrition(GpuNutritionDto? nutrition)
    {
        Calories = ParseNutrition(nutrition?.Calories);
        Protein = ParseNutrition(nutrition?.Protein);
        Carbs = ParseNutrition(nutrition?.Carbs);
        Fat = ParseNutrition(nutrition?.Fat);
        Sodium = ParseNutrition(nutrition?.Sodium);
        Fiber = ParseNutrition(nutrition?.Fiber);
    }

    private static string? NutritionValue(decimal? value) => value?.ToString(CultureInfo.InvariantCulture);

    private static decimal? ParseNutrition(string? value) =>
        decimal.TryParse(NutritionTextPolicy.CaloriesDisplay(value), NumberStyles.Number, CultureInfo.InvariantCulture, out var number)
            ? number : null;

    /// <summary>使用者進入拍照頁時呼叫，關閉「辨識完成」的常駐通知。</summary>
    public void DismissReadyNotification()
    {
        if (_readySnackbar is not null)
        {
            _snackbar.Remove(_readySnackbar);
            _readySnackbar = null;
        }
    }
}
