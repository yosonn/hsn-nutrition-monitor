using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace API_HSN.Entities
{
    [Table("RECIPES")]
    public partial class FoodRecipe
    {
        public FoodRecipe()
        {
            RecipeDiseases = new HashSet<RecipeDisease>();
            RecipeTags = new HashSet<RecipeTag>();
        }

        [Key]
        [Column("UNIQUE_ID")]
        [StringLength(36)]
        [Unicode(false)]
        public string UniqueId { get; set; } = null!;
        [Column("RECIPES_TITLE")]
        [StringLength(255)]
        public string? RecipesTitle { get; set; }
        [Column("FOOD_INGREDIENTS", TypeName = "NCLOB")]
        public string? FoodIngredients { get; set; }
        [Column("RECIPES_INSTRUCTIONS", TypeName = "NCLOB")]
        public string? RecipesInstructions { get; set; }
        [Column("VECTOR_EMBEDDING", TypeName = "NCLOB")]
        public string? VectorEmbedding { get; set; }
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

        [InverseProperty("Recipe")]
        public virtual ICollection<RecipeDisease> RecipeDiseases { get; set; }
        [InverseProperty("Recipe")]
        public virtual ICollection<RecipeTag> RecipeTags { get; set; }
    }
}
