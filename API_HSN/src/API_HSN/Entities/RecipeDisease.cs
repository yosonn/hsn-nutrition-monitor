using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace API_HSN.Entities
{
    [Table("RECIPE_DISEASES")]
    // DB 無此表，暫不使用
    public partial class RecipeDisease
    {
        [Key]
        [Column("UNIQUE_ID")]
        [StringLength(36)]
        [Unicode(false)]
        public string UniqueId { get; set; } = null!;
        [Column("RECIPE_ID")]
        [StringLength(36)]
        [Unicode(false)]
        public string RecipeId { get; set; } = null!;
        [Column("DISEASE_ID")]
        [StringLength(36)]
        [Unicode(false)]
        public string DiseaseId { get; set; } = null!;
        [Column("IS_RECOMMENDED")]
        [Precision(1)]
        public bool? IsRecommended { get; set; }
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
        [InverseProperty("RecipeDiseases")]
        public virtual DiseaseCategory Disease { get; set; } = null!;
        [ForeignKey("RecipeId")]
        [InverseProperty("RecipeDiseases")]
        public virtual FoodRecipe Recipe { get; set; } = null!;
    }
}
