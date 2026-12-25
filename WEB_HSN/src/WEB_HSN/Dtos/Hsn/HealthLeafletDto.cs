namespace WEB_HSN.Dtos.Hsn
{
    /// <summary>
    /// 衛教單張疾病分組（依疾病名稱分組的單張清單）
    /// </summary>
    public class HealthLeafletGroupDto
    {
        public string DiseaseName { get; set; } = null!;
        public List<HealthLeafletItemDto> Sheets { get; set; } = new();
    }

    /// <summary>
    /// 衛教單張清單項目
    /// </summary>
    public class HealthLeafletItemDto
    {
        public string LeafletId { get; set; } = null!;
        public string SheetName { get; set; } = null!;
        public int? SortOrder { get; set; }
    }

    /// <summary>
    /// 後端 HEALTH_LEAFLETS 的原始單筆形狀（未分組）。
    /// DDM 回的是平坦清單，分組由前端 HsnService 處理。
    /// </summary>
    public class HealthLeafletRowDto
    {
        public int? LeafletId { get; set; }
        public string? GroupName { get; set; }
        public string? Title { get; set; }
        public string? Content { get; set; }
        public string? FileUrl { get; set; }
        public DateTime? CreatedAt { get; set; }
    }

    /// <summary>
    /// 衛教單張內容（含 Base64 檔案內容）
    /// </summary>
    public class HealthLeafletContentDto
    {
        public string LeafletId { get; set; } = null!;
        public string DiseaseName { get; set; } = null!;
        public string SheetName { get; set; } = null!;
        public string? FileBase64 { get; set; }
        public string? Content { get; set; }
        public string? FileUrl { get; set; }
        public string ContentType { get; set; } = "application/pdf";
    }
}
