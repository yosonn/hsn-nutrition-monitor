namespace WEB_HSN.Services.Hsn;

public static class AiJobPresentationPolicy
{
    public static bool IsTerminal(string? status) =>
        status is "succeeded" or "failed" or "cancelled";

    public static bool CanCancel(string? status) => status is "queued" or "running";

    public static bool CanRetry(string? status, int attempts, int maxAttempts, string? errorCode) =>
        (status is "failed" or "cancelled") && attempts < maxAttempts && errorCode != "stale_context";

    public static string SafeError(string? errorCode) => errorCode switch
    {
        "lease_exhausted" => "工作重試次數已用完。",
        "worker_timeout" => "分析服務逾時，請稍後重試。",
        "invalid_input" => "工作輸入無法處理。",
        "label_unreadable" => "沒有讀到可用的營養標示。請將份量、單位及營養表拍清楚後重新上傳。",
        "stale_context" => "資料已更新，請重新建立分析",
        null or "" => "",
        _ => "工作未完成，請稍後重試或聯絡管理員。"
    };

    public static string AnalysisDisplay(string? fullReport, string? shortReport, string? jobStatus) =>
        !string.IsNullOrWhiteSpace(fullReport) ? fullReport
        : !string.IsNullOrWhiteSpace(shortReport) ? shortReport
        : jobStatus == "succeeded" ? "分析工作已完成，但沒有可顯示的報告。"
        : jobStatus == "failed" ? "分析失敗，可至 AI 工作頁重試。"
        : jobStatus is "queued" or "running" ? "分析已排入工作佇列。"
        : "尚未產生分析。";
}
