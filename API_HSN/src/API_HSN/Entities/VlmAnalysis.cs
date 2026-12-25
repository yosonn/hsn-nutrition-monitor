using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace API_HSN.Entities
{
    [Table("VLM_ANALYSIS")]
    public partial class VlmAnalysis
    {
        [Key]
        [Column("UNIQUE_ID")]
        [StringLength(36)]
        [Unicode(false)]
        public string UniqueId { get; set; } = null!;
        [Column("PHOTO_ID")]
        [StringLength(36)]
        [Unicode(false)]
        public string? PhotoId { get; set; }
        [Column("ANALYZE_REMARK", TypeName = "NCLOB")]
        public string? AnalyzeRemark { get; set; }
        [Column("INSERT_OP")]
        [StringLength(20)]
        [Unicode(false)]
        public string? InsertOp { get; set; }
        [Column("INSERT_DT", TypeName = "DATE")]
        public DateTime? InsertDt { get; set; }
        [Column("UPDATE_OP")]
        [StringLength(20)]
        [Unicode(false)]
        public string? UpdateOp { get; set; }
        [Column("UPDATE_DT", TypeName = "DATE")]
        public DateTime? UpdateDt { get; set; }

        [ForeignKey("PhotoId")]
        [InverseProperty("VlmAnalyses")]
        public virtual MealPhoto? Photo { get; set; }
    }
}
