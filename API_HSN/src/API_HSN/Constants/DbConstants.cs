namespace API_HSN.Constants;

/// <summary>
/// 資料庫結果的常數
/// </summary>
public static class DbConstant
{
    /// <summary>
    /// 查詢成功
    /// </summary>
    public const string QuerySuccess = "查詢資料成功";

    /// <summary>
    /// 查無資料
    /// </summary>
    public const string QueryNoData = "查無資料";

    public static object UpdateSuccess { get; internal set; }
    public static string InsertSuccess { get; internal set; }

    // (如果未來有需要，你也可以在這裡繼續擴充新增、修改、刪除的常數)
    // public const string InsertSuccess = "新增資料成功";
    // public const string UpdateSuccess = "更新資料成功";
}