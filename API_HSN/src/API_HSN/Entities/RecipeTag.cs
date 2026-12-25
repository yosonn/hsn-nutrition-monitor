using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace API_HSN.Entities
{
    [Table("RECIPE_TAGS")]
    public partial class RecipeTag
    {
        [Key]
        [Column("UNIQUE_ID")]
        [StringLength(36)]
        [Unicode(false)]
        public string UniqueId { get; set; } = null!;
        [Column("RECIPE_ID")]
        [StringLength(36)]
        [Unicode(false)]
        public string? RecipeId { get; set; }
        [Column("FOOD_CALORIES", TypeName = "NUMBER(10,2)")]
        public decimal? FoodCalories { get; set; }
        [Column("FOOD_PROTEIN", TypeName = "NUMBER(10,2)")]
        public decimal? FoodProtein { get; set; }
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

        [ForeignKey("RecipeId")]
        [InverseProperty("RecipeTags")]
        public virtual FoodRecipe? Recipe { get; set; }
    }
}
