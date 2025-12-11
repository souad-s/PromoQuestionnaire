
using Microsoft.EntityFrameworkCore;
using PromoQ.Domain.Database.Entities;

namespace PromoQ.Domain.Database;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Promotion> Promotions { get; set; } = null!;
    public DbSet<Rule> Rules { get; set; } = null!;
    public DbSet<Vector> Vectors { get; set; } = null!;
  

   
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Entities.Promotion>(entity =>
        {
            entity.HasKey(e => e.PromotionId);
            entity.Property(a => a.Status).HasColumnType("tinyint");
            entity.Property(a => a.TypeId).HasColumnType("tinyint");
            entity.Property(a => a.Amount).HasPrecision(10, 2);
        });

        modelBuilder.Entity<Entities.Rule>(entity =>
        {
            entity.Property(a => a.OperandId).HasColumnType("tinyint");
            entity.Property(a => a.Value).HasColumnType("varchar(max)");
            entity.Property(a => a.VectorId).HasColumnType("int");
            entity.HasKey(e => e.RuleId);
            entity.Property(a => a.RuleSet).HasColumnType("varchar").HasMaxLength(32);
            entity.Property(a => a.Tier).HasColumnType("tinyint");
            entity.Property(a => a.Key).HasColumnType("varchar").HasMaxLength(250);
           
        });

        modelBuilder.Entity<Entities.Vector>(entity =>
        {
            entity.HasKey(e => e.VectorId);
            entity.Property(a => a.VectorId).HasColumnType("smallint");
            entity.Property(a => a.ValueType).HasColumnType("tinyint");
        });

        
    }
}
