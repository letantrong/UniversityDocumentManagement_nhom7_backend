using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Common.Interfaces;
using Application.Features.DocumentWorkflow;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Application.Tests.Services;

public class DocumentWorkflowServiceTests
{
    // Mỗi test dùng tên DB riêng để tránh xung đột dữ liệu giữa các test case chạy song song hoặc liên tiếp
    private static DbContextOptions<TestDbContext> CreateOptions() =>
        new DbContextOptionsBuilder<TestDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

    // Seed sẵn User, Document (có DepartmentId & SubmittedByUserId để test gửi thông báo realtime)
    // và DocumentPermission theo đúng permissionType (Edit cho Submit/Approve/Reject, Delete cho Archive)
    private static async Task SeedDocumentAndUserAsync(
        TestDbContext dbContext,
        Guid documentId,
        Guid userId,
        DocumentPermissionType permissionType,
        bool isGranted = true)
    {
        var departmentId = Guid.NewGuid();
        dbContext.Users.Add(new User { Id = userId });
        dbContext.Documents.Add(new Document
        {
            Id = documentId,
            Code = "TL-2026-001",
            Title = "Quy định quản lý tài liệu",
            DepartmentId = departmentId,
            SubmittedByUserId = userId
        });
        dbContext.DocumentPermissions.Add(new DocumentPermission
        {
            Id = Guid.NewGuid(),
            DocumentId = documentId,
            UserId = userId,
            PermissionType = permissionType,
            IsGranted = isGranted,
            CreatedAt = DateTime.UtcNow
        });
        await dbContext.SaveChangesAsync();
    }

    // Khởi tạo service thật kết hợp với recording doubles để kiểm tra side-effect (audit log & realtime event)
    private static (
        DocumentWorkflowService WorkflowService,
        RecordingAuditLogService AuditService,
        RecordingRealtimeNotificationService RealtimeService)
        CreateWorkflowService(TestDbContext dbContext)
    {
        var auditService = new RecordingAuditLogService();
        var realtimeService = new RecordingRealtimeNotificationService();
        var permissionService = new DocumentPermissionService(dbContext, auditService);
        var workflowService = new DocumentWorkflowService(
            dbContext,
            permissionService,
            auditService,
            realtimeService);

        return (workflowService, auditService, realtimeService);
    }

    // Kiểm tra luồng SubmitAsync: Draft -> Pending, ghi lịch sử phê duyệt, audit log và sự kiện realtime
    [Fact]
    public async Task SubmitAsync_TransitionsStatus_RecordsHistoryAndAuditLog_AndSendsRealtimeEvent()
    {
        var options = CreateOptions();
        var documentId = Guid.NewGuid();
        var actorUserId = Guid.NewGuid();

        await using var dbContext = new TestDbContext(options);
        await SeedDocumentAndUserAsync(dbContext, documentId, actorUserId, DocumentPermissionType.Edit);

        var (workflowService, auditService, realtimeService) = CreateWorkflowService(dbContext);

        var result = await workflowService.SubmitAsync(documentId, actorUserId, "Trình duyệt lần 1");

        var updatedDocument = await dbContext.Documents.FirstAsync(d => d.Id == documentId);
        var history = Assert.Single(dbContext.DocumentApprovalHistories);

        Assert.Equal(documentId, result.DocumentId);
        Assert.Equal(DocumentStatus.Draft, result.PreviousStatus);
        Assert.Equal(DocumentStatus.Pending, result.CurrentStatus);
        Assert.Equal(DocumentStatus.Pending, updatedDocument.Status);
        Assert.Equal("Trình duyệt lần 1", result.ReasonOrNote);
        Assert.Equal(actorUserId, result.ActorUserId);
        Assert.Equal(AuditActionType.DocumentSubmit, history.Action);
        Assert.Contains(auditService.Actions, a => a == AuditActionType.DocumentSubmit);
        Assert.NotEmpty(realtimeService.Events);
        Assert.All(realtimeService.Events, ev => Assert.Equal("DocumentStatusChanged", ev));
    }

    // Kiểm tra luồng ApproveAsync: đưa tài liệu về Pending trước khi phê duyệt sang Approved
    [Fact]
    public async Task ApproveAsync_TransitionsToApproved_RecordsHistoryAndAuditLog_AndSendsRealtimeEvent()
    {
        var options = CreateOptions();
        var documentId = Guid.NewGuid();
        var actorUserId = Guid.NewGuid();

        await using var dbContext = new TestDbContext(options);
        await SeedDocumentAndUserAsync(dbContext, documentId, actorUserId, DocumentPermissionType.Edit);

        // Chuyển tài liệu sang Pending để thỏa mãn điều kiện trước khi Approve
        var doc = await dbContext.Documents.FirstAsync(d => d.Id == documentId);
        doc.Submit(actorUserId, DateTime.UtcNow);
        await dbContext.SaveChangesAsync();

        var (workflowService, auditService, realtimeService) = CreateWorkflowService(dbContext);

        var result = await workflowService.ApproveAsync(documentId, actorUserId, "Đồng ý phê duyệt");

        var updatedDoc = await dbContext.Documents.FirstAsync(d => d.Id == documentId);
        var history = Assert.Single(dbContext.DocumentApprovalHistories);

        Assert.Equal(DocumentStatus.Pending, result.PreviousStatus);
        Assert.Equal(DocumentStatus.Approved, result.CurrentStatus);
        Assert.Equal(DocumentStatus.Approved, updatedDoc.Status);
        Assert.Equal(AuditActionType.DocumentApprove, history.Action);
        Assert.Contains(auditService.Actions, a => a == AuditActionType.DocumentApprove);
        Assert.NotEmpty(realtimeService.Events);
        Assert.All(realtimeService.Events, ev => Assert.Equal("DocumentStatusChanged", ev));
    }

    // Kiểm tra RejectAsync ném ArgumentException khi thiếu hoặc bỏ trống lý do từ chối
    [Fact]
    public async Task RejectAsync_ThrowsArgumentException_WhenReasonIsMissing()
    {
        var options = CreateOptions();
        var documentId = Guid.NewGuid();
        var actorUserId = Guid.NewGuid();

        await using var dbContext = new TestDbContext(options);
        await SeedDocumentAndUserAsync(dbContext, documentId, actorUserId, DocumentPermissionType.Edit);

        var (workflowService, _, _) = CreateWorkflowService(dbContext);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            workflowService.RejectAsync(documentId, actorUserId, "   "));
    }

    // Kiểm tra RejectAsync hợp lệ: Pending -> Rejected và lưu đúng lý do vào lịch sử lẫn DTO kết quả
    [Fact]
    public async Task RejectAsync_TransitionsToRejected_WhenReasonProvided_AndRecordsReason()
    {
        var options = CreateOptions();
        var documentId = Guid.NewGuid();
        var actorUserId = Guid.NewGuid();

        await using var dbContext = new TestDbContext(options);
        await SeedDocumentAndUserAsync(dbContext, documentId, actorUserId, DocumentPermissionType.Edit);

        // Tài liệu phải ở trạng thái Pending trước khi thực hiện từ chối
        var doc = await dbContext.Documents.FirstAsync(d => d.Id == documentId);
        doc.Submit(actorUserId, DateTime.UtcNow);
        await dbContext.SaveChangesAsync();

        var (workflowService, auditService, realtimeService) = CreateWorkflowService(dbContext);

        var result = await workflowService.RejectAsync(
            documentId,
            actorUserId,
            "Thiếu chữ ký trưởng khoa",
            "Bổ sung lại");

        var updatedDoc = await dbContext.Documents.FirstAsync(d => d.Id == documentId);
        var history = Assert.Single(dbContext.DocumentApprovalHistories);

        Assert.Equal(DocumentStatus.Pending, result.PreviousStatus);
        Assert.Equal(DocumentStatus.Rejected, result.CurrentStatus);
        Assert.Equal(DocumentStatus.Rejected, updatedDoc.Status);
        Assert.Equal("Thiếu chữ ký trưởng khoa", result.ReasonOrNote);
        Assert.Equal("Thiếu chữ ký trưởng khoa", history.Reason);
        Assert.Equal(AuditActionType.DocumentReject, history.Action);
        Assert.Contains(auditService.Actions, a => a == AuditActionType.DocumentReject);
        Assert.NotEmpty(realtimeService.Events);
        Assert.All(realtimeService.Events, ev => Assert.Equal("DocumentStatusChanged", ev));
    }

    // Kiểm tra ArchiveAsync từ chối (UnauthorizedAccessException) khi user chỉ có quyền Edit thay vì Delete
    [Fact]
    public async Task ArchiveAsync_ThrowsUnauthorizedAccessException_WhenUserOnlyHasEditPermission()
    {
        var options = CreateOptions();
        var documentId = Guid.NewGuid();
        var actorUserId = Guid.NewGuid();

        await using var dbContext = new TestDbContext(options);
        await SeedDocumentAndUserAsync(dbContext, documentId, actorUserId, DocumentPermissionType.Edit);

        var (workflowService, _, _) = CreateWorkflowService(dbContext);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            workflowService.ArchiveAsync(documentId, actorUserId, "Lưu trữ cuối năm"));
    }

    // Kiểm tra ArchiveAsync thành công: chuyển sang Archived khi user được cấp quyền Delete
[Fact]
public async Task ArchiveAsync_TransitionsToArchived_WhenUserHasDeletePermission()
{
    var options = CreateOptions();
    var documentId = Guid.NewGuid();
    var actorUserId = Guid.NewGuid();

    await using var dbContext = new TestDbContext(options);
    await SeedDocumentAndUserAsync(dbContext, documentId, actorUserId, DocumentPermissionType.Delete);

    // Đưa tài liệu qua Draft -> Pending -> Approved trước khi lưu trữ theo quy tắc của Domain.Entities.Document
    var doc = await dbContext.Documents.FirstAsync(d => d.Id == documentId);
    var now = DateTime.UtcNow;
    doc.Submit(actorUserId, now);
    doc.Approve(actorUserId, now);
    await dbContext.SaveChangesAsync();

    var (workflowService, auditService, realtimeService) = CreateWorkflowService(dbContext);

    var result = await workflowService.ArchiveAsync(documentId, actorUserId, "Lưu trữ hồ sơ");

    var updatedDoc = await dbContext.Documents.FirstAsync(d => d.Id == documentId);
    var history = Assert.Single(dbContext.DocumentApprovalHistories);

    Assert.Equal(DocumentStatus.Approved, result.PreviousStatus);
    Assert.Equal(DocumentStatus.Archived, result.CurrentStatus);
    Assert.Equal(DocumentStatus.Archived, updatedDoc.Status);
    Assert.Equal(AuditActionType.DocumentArchive, history.Action);
    Assert.Contains(auditService.Actions, a => a == AuditActionType.DocumentArchive);
    Assert.NotEmpty(realtimeService.Events);
    Assert.All(realtimeService.Events, ev => Assert.Equal("DocumentStatusChanged", ev));
}

    // DbContext giả lập cho InMemory test, khai báo đủ DbSet và khóa chính kép của UserRole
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

    // Ghi nhận lại danh sách AuditActionType đã được ghi log trong suốt quá trình chạy test
    private sealed class RecordingAuditLogService : IAuditLogService
    {
        public List<AuditActionType> Actions { get; } = [];

        public Task LogAsync(
            AuditActionType actionType,
            string entityName,
            string? entityId,
            string? description = null,
            string? oldValues = null,
            string? newValues = null,
            Guid? actorUserId = null,
            CancellationToken cancellationToken = default)
        {
            Actions.Add(actionType);
            return Task.CompletedTask;
        }
    }

    // Ghi nhận tên các event realtime được gửi tới user, phòng ban hoặc broadcast
    private sealed class RecordingRealtimeNotificationService : IRealtimeNotificationService
    {
        public List<string> Events { get; } = [];

        public Task SendToUserAsync(
            Guid userId,
            string eventName,
            object payload,
            CancellationToken cancellationToken = default)
        {
            Events.Add(eventName);
            return Task.CompletedTask;
        }

        public Task SendToDepartmentAsync(
            Guid departmentId,
            string eventName,
            object payload,
            CancellationToken cancellationToken = default)
        {
            Events.Add(eventName);
            return Task.CompletedTask;
        }

        public Task BroadcastAsync(
            string eventName,
            object payload,
            CancellationToken cancellationToken = default)
        {
            Events.Add(eventName);
            return Task.CompletedTask;
        }
    }
}