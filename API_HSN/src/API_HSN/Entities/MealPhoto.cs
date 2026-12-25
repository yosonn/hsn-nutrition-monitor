using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace API_HSN.Entities
{
    [Table("MEAL_PHOTOS")]
    public partial class MealPhoto
    {
        public MealPhoto()
        {
            VlmAnalyses = new HashSet<VlmAnalysis>();
        }

        [Key]
        [Column("UNIQUE_ID")]
        [StringLength(36)]
        [Unicode(false)]
        public string UniqueId { get; set; } = null!;
        [Column("LOG_ID")]
        [StringLength(36)]
        [Unicode(false)]
        public string? LogId { get; set; }
        [Column("PHOTO_ID")]
        [StringLength(36)]
        [Unicode(false)]
        public string? PhotoId { get; set; }
        [Column("PHOTO_BLOB", TypeName = "BLOB")]
        public byte[]? PhotoBlob { get; set; }
        [Column("META_DATA", TypeName = "NCLOB")]
        public string? MetaData { get; set; }
        [Column("TIMING_TAG", TypeName = "DATE")]
        public DateTime? TimingTag { get; set; }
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

        [ForeignKey("LogId")]
        [InverseProperty("MealPhotos")]
        public virtual DietLog? Log { get; set; }
        [InverseProperty("Photo")]
        public virtual ICollection<VlmAnalysis> VlmAnalyses { get; set; }
    }
}
