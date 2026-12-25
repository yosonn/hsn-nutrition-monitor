namespace WEB_HSN.Enums;

/// <summary>
/// 供內建 ILogger 使用的操作類型，
/// 讓記錄檔仍能標示該筆訊息屬於哪一種操作。
/// </summary>
public enum OperateType
{
    Query,
    Insert,
    Update,
    Delete
}
