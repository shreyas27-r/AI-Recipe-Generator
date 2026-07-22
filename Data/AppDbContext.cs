using AI_Recipe_Generator.Models;
using Microsoft.EntityFrameworkCore;

namespace AI_Recipe_Generator.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<FavoriteRecipe> FavoriteRecipes => Set<FavoriteRecipe>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<FavoriteRecipe>(entity =>
        {
            entity.Property(e => e.Title).HasMaxLength(200);
            entity.Property(e => e.SourceIngredients).HasMaxLength(500);
            entity.HasIndex(e => e.CreatedAtUtc);
        });
    }
}