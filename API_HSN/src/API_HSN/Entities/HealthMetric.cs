using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace API_HSN.Entities
{
    [Table("HEALTH_METRICS")]
    public partial class HealthMetric
    {
        [Key]
        [Column("UNIQUE_ID")]
        [StringLength(36)]
        [Unicode(false)]
        public string UniqueId { get; set; } = null!;
        [Column("RECORD_DATE", TypeName = "DATE")]
        public DateTime? RecordDate { get; set; }
        [Column("USER_HEIGHT")]
        [Precision(10)]
        public int? UserHeight { get; set; }
        [Column("USER_WEIGHT", TypeName = "NUMBER(5,2)")]
        public decimal? UserWeight { get; set; }
        [Column("BLOOD_GLUCOSE", TypeName = "NUMBER(5,2)")]
        public decimal? BloodGlucose { get; set; }
        [Column("BLOOD_PRESSURE")]
        [StringLength(20)]
        public string? BloodPressure { get; set; }
        [Column("USER_ID")]
        [StringLength(36)]
        [Unicode(false)]
        public string? UserId { get; set; }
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

        [ForeignKey("UserId")]
        [InverseProperty("HealthMetrics")]
        public virtual UserInfo? User { get; set; }
        public decimal Weight { get; internal set; }
        public decimal Height { get; internal set; }
        public decimal Bmi { get; internal set; }
    }
}
