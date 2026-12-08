using System;
using System.Threading;
using System.Threading.Tasks;
using Application.Common.Interfaces;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Application.Tests.Services;

// Kiểm thử phân quyền tài liệu theo UserId, IsGranted và ExpiresAt
public class DocumentPermissionServiceTests
{
    private static DbContextOptions<TestDbContext> CreateOptions() =>
        new DbContextOptionsBuilder<TestDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

    [Fact]
    public async Task HasPermissionAsync_ReturnsTrue_WhenDirectUserPermissionIsGrantedAndNotExpired()
    {
        var options = CreateOptions();
        var documentId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        await using var dbContext = new TestDbContext(options);
        dbContext.Documents.Add(new Document
        {
            Id = documentId,
            Title = "Quy chế đào tạo"
        });
        dbContext.Users.Add(new User
        {
            Id = userId
        });
        dbContext.DocumentPermissions.Add(new DocumentPermission
        {
            Id = Guid.NewGuid(),
            DocumentId = documentId,
            UserId = userId,
            PermissionType = DocumentPermissionType.Edit,
            IsGranted = true,
            ExpiresAt = DateTime.UtcNow.AddHours(2),
            CreatedAt = DateTime.UtcNow
        });
        await dbContext.SaveChangesAsync();

        var service = new DocumentPermissionService(dbContext, new NoOpAuditLogService());

        var result = await service.HasPermissionAsync(
            documentId,
            userId,
            DocumentPermissionType.Edit,
            CancellationToken.None);

        Assert.True(result);
    }

    [Fact]
    public async Task HasPermissionAsync_ReturnsFalse_WhenPermissionIsExpired()
    {
        var options = CreateOptions();
        var documentId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        await using var dbContext = new TestDbContext(options);
        dbContext.Documents.Add(new Document
        {
            Id = documentId,
            Title = "Quy chế đào tạo"
        });
        dbContext.Users.Add(new User
        {
            Id = userId
        });
        dbContext.DocumentPermissions.Add(new DocumentPermission
        {
            Id = Guid.NewGuid(),
            DocumentId = documentId,
            UserId = userId,
            PermissionType = DocumentPermissionType.Edit,
            IsGranted = true,
            ExpiresAt = DateTime.UtcNow.AddMinutes(-5),
            CreatedAt = DateTime.UtcNow.AddHours(-1)
        });
        await dbContext.SaveChangesAsync();

        var service = new DocumentPermissionService(dbContext, new NoOpAuditLogService());

        var result = await service.HasPermissionAsync(
            documentId,
            userId,
            DocumentPermissionType.Edit,
            CancellationToken.None);

        Assert.False(result);
    }

    [Fact]
    public async Task EnsurePermissionAsync_ThrowsUnauthorizedAccessException_WhenPermissionDenied()
    {
        var options = CreateOptions();
        var documentId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        await using var dbContext = new TestDbContext(options);
        dbContext.Documents.Add(new Document
        {
            Id = documentId,
            Title = "Biên bản họp"
        });
        dbContext.Users.Add(new User
        {
            Id = userId
        });
        dbContext.DocumentPermissions.Add(new DocumentPermission
        {
            Id = Guid.NewGuid(),
            DocumentId = documentId,
            UserId = userId,
            PermissionType = DocumentPermissionType.Delete,
            IsGranted = false,
            CreatedAt = DateTime.UtcNow
        });
        await dbContext.SaveChangesAsync();

        var service = new DocumentPermissionService(dbContext, new NoOpAuditLogService());

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.EnsurePermissionAsync(
                documentId,
                userId,
                DocumentPermissionType.Delete,
                CancellationToken.None));
    }

    // DbContext giả lập cho unit test, cấu hình khóa kép cho UserRole giống ApplicationDbContext
    private sealed class TestDbContext(DbContextOptions<TestDbContext> options)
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

            modelBuilder.Entity<UserRole>(entity =>
            {
                entity.HasKey(ur => new { ur.UserId, ur.RoleId });
                entity.HasOne(ur => ur.User)
                    .WithMany(u => u.UserRoles)
                    .HasForeignKey(ur => ur.UserId);
                entity.HasOne(ur => ur.Role)
                    .WithMany(r => r.UserRoles)
                    .HasForeignKey(ur => ur.RoleId);
            });
        }
    }

    // Stub IAuditLogService phục vụ unit test
    private sealed class NoOpAuditLogService : IAuditLogService
    {
        public Task LogAsync(
            AuditActionType actionType,
            string entityName,
            string? entityId,
            string? description = null,
            string? oldValues = null,
            string? newValues = null,
            Guid? actorUserId = null,
            CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }
}