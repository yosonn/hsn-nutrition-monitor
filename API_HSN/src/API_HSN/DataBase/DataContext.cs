using System;
using System.Collections.Generic;
using API_HSN.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace API_HSN.DataBase
{
    public partial class DataContext : DbContext
    {
        public DataContext()
        {
        }

        public DataContext(DbContextOptions<DataContext> options)
            : base(options)
        {
        }

        public virtual DbSet<DietLog> DietLogs { get; set; } = null!;
        public virtual DbSet<DiseaseCategory> DiseaseCategories { get; set; } = null!;
        public virtual DbSet<FoodRecipe> FoodRecipes { get; set; } = null!;
        public virtual DbSet<HealthMetric> HealthMetrics { get; set; } = null!;
        public virtual DbSet<MealPhoto> MealPhotos { get; set; } = null!;
        public virtual DbSet<RecipeTag> RecipeTags { get; set; } = null!;
        public virtual DbSet<UserInfo> UserInfos { get; set; } = null!;
        public virtual DbSet<VlmAnalysis> VlmAnalyses { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<DietLog>(entity =>
            {
                entity.Property(e => e.InsertDt).HasDefaultValueSql("GETDATE()");

                entity.Property(e => e.UpdateDt).HasDefaultValueSql("GETDATE()");

                entity.HasOne(d => d.User)
                    .WithMany(p => p.DietLogs)
                    .HasForeignKey(d => d.UserId)
                    .HasConstraintName("FK_DIET_LOGS_USER");
            });

            modelBuilder.Entity<DiseaseCategory>(entity =>
            {
                entity.Property(e => e.InsertDt).HasDefaultValueSql("GETDATE()");

                entity.Property(e => e.UpdateDt).HasDefaultValueSql("GETDATE()");
            });

            modelBuilder.Entity<FoodRecipe>(entity =>
            {
                entity.Property(e => e.InsertDt).HasDefaultValueSql("GETDATE()");

                entity.Property(e => e.UpdateDt).HasDefaultValueSql("GETDATE()");
            });

            modelBuilder.Entity<HealthMetric>(entity =>
            {
                entity.Property(e => e.InsertDt).HasDefaultValueSql("GETDATE()");

                entity.Property(e => e.UpdateDt).HasDefaultValueSql("GETDATE()");

                entity.HasOne(d => d.User)
                    .WithMany(p => p.HealthMetrics)
                    .HasForeignKey(d => d.UserId)
                    .HasConstraintName("FK_HEALTH_METRICS_USER");
            });

            modelBuilder.Entity<MealPhoto>(entity =>
            {
                entity.Property(e => e.InsertDt).HasDefaultValueSql("GETDATE()");

                entity.Property(e => e.UpdateDt).HasDefaultValueSql("GETDATE()");

                entity.HasOne(d => d.Log)
                    .WithMany(p => p.MealPhotos)
                    .HasForeignKey(d => d.LogId)
                    .HasConstraintName("FK_MEAL_PHOTOS_LOG");
            });

            modelBuilder.Entity<RecipeTag>(entity =>
            {
                entity.Property(e => e.InsertDt).HasDefaultValueSql("GETDATE()");

                entity.Property(e => e.UpdateDt).HasDefaultValueSql("GETDATE()");

                entity.HasOne(d => d.Recipe)
                    .WithMany(p => p.RecipeTags)
                    .HasForeignKey(d => d.RecipeId)
                    .HasConstraintName("FK_RECIPE_TAGS_RECIPE");
            });

            modelBuilder.Entity<UserInfo>(entity =>
            {
                entity.Property(e => e.InsertDt).HasDefaultValueSql("GETDATE()");

                entity.Property(e => e.UpdateDt).HasDefaultValueSql("GETDATE()");
            });

            modelBuilder.Entity<VlmAnalysis>(entity =>
            {
                entity.Property(e => e.InsertDt).HasDefaultValueSql("GETDATE()");

                entity.Property(e => e.UpdateDt).HasDefaultValueSql("GETDATE()");

                entity.HasOne(d => d.Photo)
                    .WithMany(p => p.VlmAnalyses)
                    .HasForeignKey(d => d.PhotoId)
                    .HasConstraintName("FK_VLM_ANALYSIS_PHOTO");
            });

            OnModelCreatingPartial(modelBuilder);
        }

        partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
    }
}
