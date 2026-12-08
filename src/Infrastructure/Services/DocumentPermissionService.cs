using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Common.Interfaces;
using Application.Features.DocumentPermissions;
using Domain.Entities;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Services
{
    // Triển khai dịch vụ kiểm tra và quản lý phân quyền tài liệu
    public class DocumentPermissionService : IDocumentPermissionService
    {
        private readonly IApplicationDbContext _dbContext;
        private readonly IAuditLogService _auditLogService;

        public DocumentPermissionService(
            IApplicationDbContext dbContext,
            IAuditLogService auditLogService)
        {
            _dbContext = dbContext;
            _auditLogService = auditLogService;
        }

        // Kiểm tra người dùng có quyền chỉ định trên tài liệu hay không
        public async Task<bool> HasPermissionAsync(
            Guid documentId,
            Guid userId,
            DocumentPermissionType permissionType,
            CancellationToken cancellationToken = default)
        {
            var effective = await GetEffectivePermissionsAsync(documentId, userId, cancellationToken);
            return effective.Permissions.Contains(permissionType);
        }

        // Kiểm tra và ném UnauthorizedAccessException nếu người dùng thiếu quyền
        public async Task EnsurePermissionAsync(
            Guid documentId,
            Guid userId,
            DocumentPermissionType permissionType,
            CancellationToken cancellationToken = default)
        {
            var allowed = await HasPermissionAsync(documentId, userId, permissionType, cancellationToken);
            if (!allowed)
            {
                throw new UnauthorizedAccessException(
                    $"Người dùng không có quyền {permissionType} đối với tài liệu {documentId}.");
            }
        }

        // Lấy danh sách quyền hiệu lực của người dùng (theo UserId, RoleId, DepartmentId, IsGranted và ExpiresAt)
        public async Task<EffectiveDocumentPermissionsDto> GetEffectivePermissionsAsync(
            Guid documentId,
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            // Kiểm tra tài liệu có tồn tại hay không
            var documentExists = await _dbContext.Documents
                .AnyAsync(d => d.Id == documentId, cancellationToken);

            if (!documentExists)
            {
                throw new KeyNotFoundException($"Không tìm thấy tài liệu với Id '{documentId}'.");
            }

            // Lấy thông tin người dùng (bao gồm DepartmentId)
            var user = await _dbContext.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

            if (user is null)
            {
                return new EffectiveDocumentPermissionsDto(
                    documentId,
                    userId,
                    Array.Empty<DocumentPermissionType>());
            }

            // Lấy danh sách role hiện tại của người dùng
            var roleIds = await _dbContext.UserRoles
                .AsNoTracking()
                .Where(ur => ur.UserId == userId)
                .Select(ur => ur.RoleId)
                .ToListAsync(cancellationToken);

            var now = DateTime.UtcNow;

            // Tổng hợp quyền được cấp và còn hạn theo UserId, RoleId hoặc DepartmentId
            var permissions = await _dbContext.DocumentPermissions
                .AsNoTracking()
                .Where(p =>
                    p.DocumentId == documentId &&
                    p.IsGranted &&
                    (p.ExpiresAt == null || p.ExpiresAt > now) &&
                    (
                        p.UserId == userId ||
                        (p.RoleId.HasValue && roleIds.Contains(p.RoleId.Value)) ||
                        (user.DepartmentId.HasValue &&
                         p.DepartmentId.HasValue &&
                         p.DepartmentId.Value == user.DepartmentId.Value)
                    ))
                .Select(p => p.PermissionType)
                .Distinct()
                .ToListAsync(cancellationToken);

            return new EffectiveDocumentPermissionsDto(
                documentId,
                userId,
                permissions);
        }

        // Lấy danh sách cấu hình phân quyền của tài liệu
        public async Task<IReadOnlyList<DocumentPermissionDto>> GetDocumentPermissionsAsync(
            Guid documentId,
            CancellationToken cancellationToken = default)
        {
            var documentExists = await _dbContext.Documents
                .AnyAsync(d => d.Id == documentId, cancellationToken);

            if (!documentExists)
            {
                throw new KeyNotFoundException($"Không tìm thấy tài liệu với Id '{documentId}'.");
            }

            return await _dbContext.DocumentPermissions
                .AsNoTracking()
                .Where(p => p.DocumentId == documentId)
                .OrderByDescending(p => p.CreatedAt)
                .Select(p => new DocumentPermissionDto(
                    p.Id,
                    p.DocumentId,
                    p.UserId,
                    p.RoleId,
                    p.DepartmentId,
                    p.PermissionType,
                    p.IsGranted,
                    p.ExpiresAt,
                    p.CreatedAt))
                .ToListAsync(cancellationToken);
        }

        // Gán quyền cho User, Role hoặc Department và ghi nhận Audit Log
        public async Task<DocumentPermissionDto> GrantPermissionAsync(
            Guid documentId,
            Guid actorUserId,
            GrantDocumentPermissionRequest request,
            CancellationToken cancellationToken = default)
        {
            // Bắt buộc chỉ định ít nhất một đích nhận quyền
            if (!request.UserId.HasValue && !request.RoleId.HasValue && !request.DepartmentId.HasValue)
            {
                throw new ArgumentException("Phải chọn ít nhất một đối tượng: User, Role hoặc Department.");
            }

            var documentExists = await _dbContext.Documents
                .AnyAsync(d => d.Id == documentId, cancellationToken);

            if (!documentExists)
            {
                throw new KeyNotFoundException($"Không tìm thấy tài liệu với Id '{documentId}'.");
            }

            var entity = new DocumentPermission
            {
                Id = Guid.NewGuid(),
                DocumentId = documentId,
                UserId = request.UserId,
                RoleId = request.RoleId,
                DepartmentId = request.DepartmentId,
                PermissionType = request.PermissionType,
                IsGranted = request.IsGranted,
                ExpiresAt = request.ExpiresAt,
                CreatedAt = DateTime.UtcNow
            };

            _dbContext.DocumentPermissions.Add(entity);
            await _dbContext.SaveChangesAsync(cancellationToken);

            // Ghi nhận thay đổi phân quyền vào Audit Log
            await _auditLogService.LogAsync(
                AuditActionType.PermissionChange,
                nameof(DocumentPermission),
                entity.Id.ToString(),
                $"Cập nhật quyền '{entity.PermissionType}' (IsGranted={entity.IsGranted}) cho tài liệu '{documentId}'.",
                oldValues: null,
                newValues: $"{entity.PermissionType}, IsGranted={entity.IsGranted}, User={entity.UserId}, Role={entity.RoleId}, Dept={entity.DepartmentId}",
                actorUserId: actorUserId,
                cancellationToken: cancellationToken);

            return new DocumentPermissionDto(
                entity.Id,
                entity.DocumentId,
                entity.UserId,
                entity.RoleId,
                entity.DepartmentId,
                entity.PermissionType,
                entity.IsGranted,
                entity.ExpiresAt,
                entity.CreatedAt);
        }

        // Thu hồi một bản ghi phân quyền và ghi nhận Audit Log
        public async Task RevokePermissionAsync(
            Guid documentId,
            Guid permissionId,
            Guid actorUserId,
            CancellationToken cancellationToken = default)
        {
            var entity = await _dbContext.DocumentPermissions
                .FirstOrDefaultAsync(p => p.Id == permissionId && p.DocumentId == documentId, cancellationToken)
                ?? throw new KeyNotFoundException($"Không tìm thấy bản ghi phân quyền '{permissionId}' của tài liệu '{documentId}'.");

            var oldSummary = $"{entity.PermissionType}, IsGranted={entity.IsGranted}, User={entity.UserId}, Role={entity.RoleId}, Dept={entity.DepartmentId}";

            _dbContext.DocumentPermissions.Remove(entity);
            await _dbContext.SaveChangesAsync(cancellationToken);

            // Ghi nhận thu hồi phân quyền vào Audit Log
            await _auditLogService.LogAsync(
                AuditActionType.PermissionChange,
                nameof(DocumentPermission),
                entity.Id.ToString(),
                $"Thu hồi phân quyền '{entity.PermissionType}' khỏi tài liệu '{documentId}'.",
                oldValues: oldSummary,
                newValues: null,
                actorUserId: actorUserId,
                cancellationToken: cancellationToken);
        }
    }
}