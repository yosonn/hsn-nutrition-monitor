namespace WEB_HSN.Dtos.Hsn
{
    /// <summary>當日 AI 飲食分析（AgentBuilder HSN_MEAL 產出）</summary>
    public class DailyAnalysisDto
    {
        public string? Date { get; set; }

        /// <summary>短建議 JSON（LLM5），卡片顯示</summary>
        public string? ShortJson { get; set; }

        /// <summary>完整 Markdown 報告（LLM7），對話框顯示</summary>
        public string? FullReport { get; set; }

        public DateTime? UpdateDt { get; set; }
    }

    /// <summary>LLM5 短建議 JSON 的結構（用於解析卡片顯示）</summary>
    public class DailyShortAdviceDto
    {
        public string? meal_period { get; set; }
        public string? food_name { get; set; }
        public string? calories { get; set; }
        public string? health_status { get; set; }
        public string? core_advice { get; set; }
    }
}
