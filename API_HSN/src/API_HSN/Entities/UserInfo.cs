using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace API_HSN.Entities
{
    [Table("USERS")]
    public partial class UserInfo
    {
        public UserInfo()
        {
            DietLogs = new HashSet<DietLog>();
            HealthMetrics = new HashSet<HealthMetric>();
            UserDiseases = new HashSet<UserDisease>();
        }

        [Key]
        [Column("UNIQUE_ID")]
        [StringLength(36)]
        [Unicode(false)]
        public string UniqueId { get; set; } = null!;
        [Column("USER_NAME")]
        [StringLength(255)]
        public string? UserName { get; set; }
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
        [Column("ENABLE_FLAG")]
        [Precision(1)]
        public bool? EnableFlag { get; set; }

        [InverseProperty("User")]
        public virtual ICollection<DietLog> DietLogs { get; set; }
        [InverseProperty("User")]
        public virtual ICollection<HealthMetric> HealthMetrics { get; set; }
        [InverseProperty("User")]
        public virtual ICollection<UserDisease> UserDiseases { get; set; }
    }
}
