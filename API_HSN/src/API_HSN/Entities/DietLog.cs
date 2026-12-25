using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace API_HSN.Entities
{
    [Table("DIET_LOGS")]
    public partial class DietLog
    {
        public DietLog()
        {
            MealPhotos = new HashSet<MealPhoto>();
        }

        [Key]
        [Column("UNIQUE_ID")]
        [StringLength(36)]
        [Unicode(false)]
        public string UniqueId { get; set; } = null!;
        [Column("MEAL_TYPE")]
        [StringLength(50)]
        public string? MealType { get; set; }
        [Column("RECORD_TIME", TypeName = "DATE")]
        public DateTime? RecordTime { get; set; }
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
        [InverseProperty("DietLogs")]
        public virtual UserInfo? User { get; set; }
        [InverseProperty("Log")]
        public virtual ICollection<MealPhoto> MealPhotos { get; set; }
    }
}
