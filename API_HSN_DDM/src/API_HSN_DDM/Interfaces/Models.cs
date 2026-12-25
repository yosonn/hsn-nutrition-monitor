using System.Collections.Generic;

namespace API_HSN_DDM.Models
{
    // ✅ Enum（全專案唯一）
    public enum OperateType
    {
        Query,
        Insert,
        Update,
        Delete
    }

    // ✅ Log 介面（唯一）
    public interface ILogService
    {
        void Error(string message, object? data, OperateType operateType);
        void Information(string v1, string v2, OperateType query);
    }

    // ✅ API 回傳格式
    public class ResponseModel<T>
    {
        public int Status { get; set; }
        public string Description { get; set; } = "";
        public List<T>? Results { get; set; }
    }

    // ✅ 狀態碼
    public static class ResponseStatus
    {
        // 公開 wrapper 契約與核心 API/WEB 一致：成功 1，失敗 0。
        public const int Failed = 0;
        public const int Success = 1;
    }

    // ✅ 錯誤回傳工具（保留一個就好）
    public static class ResponseMapper
    {
        public static ResponseModel<T> GenerateErrorResponse<T>(string message)
        {
            return new ResponseModel<T>
            {
                Status = ResponseStatus.Failed,
                Description = message,
                Results = null
            };
        }
    }
}

