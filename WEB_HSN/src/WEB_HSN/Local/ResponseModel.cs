// 取代馬偕內部私有 NuGet 套件 ResponseModel（原 8.1.0）的本地實作。
// 命名空間與型別簽章刻意與原套件保持一致，呼叫端不需要改動；
// 若日後改回私有來源，只要刪掉本檔並還原 csproj 的 PackageReference 即可。
using System.Text.Json.Serialization;

namespace ResponseModel;

public enum ResponseStatus
{
    Failed = 0,
    Success = 1
}

public static class ResponseConstant
{
    public const string QuerySuccess = "查詢資料成功";
    public const string QueryNoData = "查無資料";
    public const string QueryFailed = "查詢資料失敗";
    public const string InsertSuccess = "新增資料成功";
    public const string InsertFailed = "新增資料失敗";
    public const string UpdateSuccess = "更新資料成功";
    public const string UpdateFailed = "更新資料失敗";
    public const string DeleteSuccess = "刪除資料成功";
    public const string DeleteFailed = "刪除資料失敗";
    public const string ParametersAreEmpty = "查詢條件不能全部為空";
    public const string NotFindData = "查無符合條件的資料";
}

/// <summary>後端 API 的統一回應格式，JSON 欄位名稱需與 API_HSN 一致。</summary>
public class ResponseModel<TModel>
{
    [JsonPropertyName("status")]
    public ResponseStatus Status { get; set; }

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("results")]
    public List<TModel>? Results { get; set; }
}

/// <summary>單筆版本的回應格式，序列化後仍沿用 results 欄位名。</summary>
public class ResponseSingleModel<TModel>
{
    [JsonPropertyName("status")]
    public ResponseStatus Status { get; set; }

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("results")]
    public TModel? Result { get; set; }
}

public static class ResponseMapper
{
    public static bool IsSuccess<TModel>(this ResponseModel<TModel> model)
        => model.Status == ResponseStatus.Success;

    public static bool IsNoData<TModel>(this ResponseModel<TModel> model)
        => model.Results is null || model.Results.Count == 0;

    public static bool TryGetResults<TModel>(this ResponseModel<TModel> model, out List<TModel> results)
    {
        results = model.Results ?? [];
        return model.IsSuccess() && results.Count > 0;
    }

    public static ResponseModel<TModel> GenerateSuccessResponse<TModel>(
        List<TModel>? results = null,
        string description = ResponseConstant.QuerySuccess)
        => new()
        {
            Status = ResponseStatus.Success,
            Description = description,
            Results = results ?? []
        };

    public static ResponseModel<TModel> GenerateErrorResponse<TModel>(
        string description = ResponseConstant.QueryFailed)
        => new()
        {
            Status = ResponseStatus.Failed,
            Description = description,
            Results = []
        };
}
