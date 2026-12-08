using System;
using System.Threading;
using System.Threading.Tasks;
using Application.Common.Interfaces;
using Application.Features.DocumentWorkflow;
using Domain.Entities;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Application.Features.DocumentPermissions;


namespace Infrastructure.Services
{
    public class DocumentWorkflowService : IDocumentWorkflowService
    {
        private readonly IApplicationDbContext _dbContext;
        private readonly IDocumentPermissionService _permissionService;
        private readonly IAuditLogService _auditLogService;
        private readonly IRealtimeNotificationService _realtimeService;

        public DocumentWorkflowService(
            IApplicationDbContext dbContext,
            IDocumentPermissionService permissionService,
            IAuditLogService auditLogService,
            IRealtimeNotificationService realtimeService)
        {
            _dbContext = dbContext;
            _permissionService = permissionService;
            _auditLogService = auditLogService;
            _realtimeService = realtimeService;
        }

        public async Task<DocumentWorkflowResultDto> SubmitAsync(
            Guid documentId,
            Guid actorUserId,
            string? note = null,
            CancellationToken cancellationToken = default)
        {
            var document = await GetDocumentOrThrowAsync(documentId, cancellationToken);
            var previousStatus = document.Status;
            var now = DateTime.UtcNow;

            await _permissionService.EnsurePermissionAsync(
                documentId,
                actorUserId,
                DocumentPermissionType.Edit,
                cancellationToken);

            document.Submit(actorUserId, now);

            AddHistory(
                document.Id,
                AuditActionType.DocumentSubmit,
                previousStatus,
                document.Status,
                actorUserId,
                now,
                reason: null,
                note: note);

            await _dbContext.SaveChangesAsync(cancellationToken);

            await _auditLogService.LogAsync(
                AuditActionType.DocumentSubmit,
                nameof(Document),
                document.Id.ToString(),
                $"Trình duyệt tài liệu '{document.Code}' ({previousStatus} -> {document.Status}).",
                oldValues: previousStatus.ToString(),
                newValues: document.Status.ToString(),
                actorUserId: actorUserId,
                cancellationToken: cancellationToken);

            await NotifyStatusChangedAsync(document, previousStatus, null, note, now, cancellationToken);

            return new DocumentWorkflowResultDto(
                document.Id,
                previousStatus,
                document.Status,
                note,
                actorUserId,
                now);
        }

        public async Task<DocumentWorkflowResultDto> ApproveAsync(
            Guid documentId,
            Guid actorUserId,
            string? note = null,
            CancellationToken cancellationToken = default)
        {
            var document = await GetDocumentOrThrowAsync(documentId, cancellationToken);
            var previousStatus = document.Status;
            var now = DateTime.UtcNow;

            await _permissionService.EnsurePermissionAsync(
                documentId,
                actorUserId,
                DocumentPermissionType.Edit,
                cancellationToken);

            document.Approve(actorUserId, now);

            AddHistory(
                document.Id,
                AuditActionType.DocumentApprove,
                previousStatus,
                document.Status,
                actorUserId,
                now,
                reason: null,
                note: note);

            await _dbContext.SaveChangesAsync(cancellationToken);

            await _auditLogService.LogAsync(
                AuditActionType.DocumentApprove,
                nameof(Document),
                document.Id.ToString(),
                $"Phê duyệt tài liệu '{document.Code}' ({previousStatus} -> {document.Status}).",
                oldValues: previousStatus.ToString(),
                newValues: document.Status.ToString(),
                actorUserId: actorUserId,
                cancellationToken: cancellationToken);

            await NotifyStatusChangedAsync(document, previousStatus, null, note, now, cancellationToken);

            return new DocumentWorkflowResultDto(
                document.Id,
                previousStatus,
                document.Status,
                note,
                actorUserId,
                now);
        }

        public async Task<DocumentWorkflowResultDto> RejectAsync(
            Guid documentId,
            Guid actorUserId,
            string reason,
            string? note = null,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(reason))
            {
                throw new ArgumentException("Lý do từ chối là bắt buộc khi từ chối tài liệu.", nameof(reason));
            }

            var document = await GetDocumentOrThrowAsync(documentId, cancellationToken);
            var previousStatus = document.Status;
            var now = DateTime.UtcNow;

            await _permissionService.EnsurePermissionAsync(
                documentId,
                actorUserId,
                DocumentPermissionType.Edit,
                cancellationToken);

            var trimmedReason = reason.Trim();
            document.Reject(actorUserId, trimmedReason, now);

            AddHistory(
                document.Id,
                AuditActionType.DocumentReject,
                previousStatus,
                document.Status,
                actorUserId,
                now,
                reason: trimmedReason,
                note: note);

            await _dbContext.SaveChangesAsync(cancellationToken);

            await _auditLogService.LogAsync(
                AuditActionType.DocumentReject,
                nameof(Document),
                document.Id.ToString(),
                $"Từ chối tài liệu '{document.Code}'. Lý do: {trimmedReason}",
                oldValues: previousStatus.ToString(),
                newValues: document.Status.ToString(),
                actorUserId: actorUserId,
                cancellationToken: cancellationToken);

            await NotifyStatusChangedAsync(document, previousStatus, trimmedReason, note, now, cancellationToken);

            return new DocumentWorkflowResultDto(
                document.Id,
                previousStatus,
                document.Status,
                trimmedReason,
                actorUserId,
                now);
        }

        public async Task<DocumentWorkflowResultDto> ArchiveAsync(
            Guid documentId,
            Guid actorUserId,
            string? note = null,
            CancellationToken cancellationToken = default)
        {
            var document = await GetDocumentOrThrowAsync(documentId, cancellationToken);
            var previousStatus = document.Status;
            var now = DateTime.UtcNow;

            await _permissionService.EnsurePermissionAsync(
                documentId,
                actorUserId,
                DocumentPermissionType.Delete,
                cancellationToken);

            document.Archive(now);

            AddHistory(
                document.Id,
                AuditActionType.DocumentArchive,
                previousStatus,
                document.Status,
                actorUserId,
                now,
                reason: note,
                note: note);

            await _dbContext.SaveChangesAsync(cancellationToken);

            await _auditLogService.LogAsync(
                AuditActionType.DocumentArchive,
                nameof(Document),
                document.Id.ToString(),
                $"Lưu trữ tài liệu '{document.Code}' ({previousStatus} -> {document.Status}).",
                oldValues: previousStatus.ToString(),
                newValues: document.Status.ToString(),
                actorUserId: actorUserId,
                cancellationToken: cancellationToken);

            await NotifyStatusChangedAsync(document, previousStatus, null, note, now, cancellationToken);

            return new DocumentWorkflowResultDto(
                document.Id,
                previousStatus,
                document.Status,
                note,
                actorUserId,
                now);
        }

        private async Task<Document> GetDocumentOrThrowAsync(Guid documentId, CancellationToken cancellationToken)
        {
            return await _dbContext.Documents
                .FirstOrDefaultAsync(d => d.Id == documentId, cancellationToken)
                ?? throw new KeyNotFoundException($"Không tìm thấy tài liệu với Id '{documentId}'.");
        }

        private void AddHistory(
            Guid documentId,
            AuditActionType action,
            DocumentStatus fromStatus,
            DocumentStatus toStatus,
            Guid actorUserId,
            DateTime actionAt,
            string? reason,
            string? note)
        {
            _dbContext.DocumentApprovalHistories.Add(new DocumentApprovalHistory
            {
                Id = Guid.NewGuid(),
                DocumentId = documentId,
                Action = action,
                FromStatus = fromStatus,
                ToStatus = toStatus,
                ActorUserId = actorUserId,
                ActionAt = actionAt,
                Reason = reason,
                Note = note
            });
        }

        private Task NotifyStatusChangedAsync(
            Document document,
            DocumentStatus previousStatus,
            string? reason,
            string? note,
            DateTime occurredAt,
            CancellationToken cancellationToken)
        {
            var payload = new
            {
                document.Id,
                document.Code,
                document.Title,
                PreviousStatus = previousStatus,
                CurrentStatus = document.Status,
                document.DepartmentId,
                document.ReviewedByUserId,
                document.ReviewedAt,
                Reason = reason,
                Note = note,
                OccurredAt = occurredAt
            };

            return Task.WhenAll(
                _realtimeService.SendToUserAsync(
                    document.SubmittedByUserId,
                    "DocumentStatusChanged",
                    payload,
                    cancellationToken),
                _realtimeService.SendToDepartmentAsync(
                    document.DepartmentId,
                    "DocumentStatusChanged",
                    payload,
                    cancellationToken));
        }
    }
}