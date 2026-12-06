using CodeTogether.Models;
using Microsoft.EntityFrameworkCore;

namespace CodeTogether.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<CodeRoom> CodeRooms => Set<CodeRoom>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CodeRoom>(entity =>
        {
            entity.HasKey(room => room.Id);
            entity.HasIndex(room => room.Code).IsUnique();
            entity.Property(room => room.Code).HasMaxLength(8).IsRequired();
            entity.Property(room => room.Name).HasMaxLength(80).IsRequired();
            entity.Property(room => room.Language).HasMaxLength(20).IsRequired();
            entity.Property(room => room.CodeContent).IsRequired();
        });
    }
}
