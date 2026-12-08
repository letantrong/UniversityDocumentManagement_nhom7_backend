using Application.Common.Interfaces;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Application.Tests.Services;

// Stub IApplicationDbContext đầy đủ mọi DbSet theo đúng interface của dự án
internal sealed class TestDbContext(DbContextOptions<TestDbContext> options)
    : DbContext(options), IApplicationDbContext
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<DocumentStation> Stations => Set<DocumentStation>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<DocumentPermission> DocumentPermissions => Set<DocumentPermission>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<DocumentApprovalHistory> DocumentApprovalHistories => Set<DocumentApprovalHistory>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    base.OnModelCreating(modelBuilder);

    // Khai báo khóa chính composite cho UserRole nếu dùng UserId + RoleId (hoặc đổi thành HasKey(ur => ur.Id) nếu entity có Id)
    modelBuilder.Entity<UserRole>()
        .HasKey(ur => new { ur.UserId, ur.RoleId });
}
}
