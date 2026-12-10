using InvestFlow.Models;
using Microsoft.EntityFrameworkCore;

namespace InvestFlow.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Asset> Assets => Set<Asset>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Asset>(entity =>
        {
            entity.HasIndex(a => a.Ticker).IsUnique();
            entity.Property(a => a.Ticker).HasMaxLength(10);
            entity.Property(a => a.Name).HasMaxLength(100);
            entity.Property(a => a.Type).HasMaxLength(20);
            entity.Property(a => a.Price).HasPrecision(18, 2);

            entity.HasData(
                new Asset { Id = 1, Ticker = "MXRF11", Name = "Maxi Renda FII", Type = "REIT", Price = 9.85m },
                new Asset { Id = 2, Ticker = "HGLG11", Name = "CSHG Logística FII", Type = "REIT", Price = 158.40m },
                new Asset { Id = 3, Ticker = "PETR4", Name = "Petrobras PN", Type = "Stock", Price = 37.20m },
                new Asset { Id = 4, Ticker = "ITSA4", Name = "Itaúsa PN", Type = "Stock", Price = 10.95m }
            );
        });
    }
}