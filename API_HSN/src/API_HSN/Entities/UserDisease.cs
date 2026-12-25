using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace API_HSN.Entities
{
    [Table("USER_DISEASES")]
    // DB 無此表，暫不使用
    public partial class UserDisease
    {
        [Key]
        [Column("UNIQUE_ID")]
        [StringLength(36)]
        [Unicode(false)]
        public string UniqueId { get; set; } = null!;
        [Column("USER_ID")]
        [StringLength(36)]
        [Unicode(false)]
        public string? UserId { get; set; }
        [Column("DISEASE_ID")]
        [StringLength(36)]
        [Unicode(false)]
        public string? DiseaseId { get; set; }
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

        [ForeignKey("DiseaseId")]
        [InverseProperty("UserDiseases")]
        public virtual DiseaseCategory? Disease { get; set; }
        [ForeignKey("UserId")]
        [InverseProperty("UserDiseases")]
        public virtual UserInfo? User { get; set; }
    }
}
