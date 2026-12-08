using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Domain.Enums;
namespace Application.Features.DocumentPermissions
{
    // Định nghĩa các phương thức kiểm tra và quản lý phân quyền tài liệu
    public interface IDocumentPermissionService
    {
        // Kiểm tra người dùng có quyền chỉ định trên tài liệu hay không
        Task<bool> HasPermissionAsync(
            Guid documentId,
            Guid userId,
            DocumentPermissionType permissionType,
            CancellationToken cancellationToken = default);

        // Kiểm tra và ném UnauthorizedAccessException nếu thiếu quyền
        Task EnsurePermissionAsync(
            Guid documentId,
            Guid userId,
            DocumentPermissionType permissionType,
            CancellationToken cancellationToken = default);

        // Lấy danh sách quyền hiệu lực của người dùng trên tài liệu
        Task<EffectiveDocumentPermissionsDto> GetEffectivePermissionsAsync(
            Guid documentId,
            Guid userId,
            CancellationToken cancellationToken = default);

        // Lấy danh sách cấu hình phân quyền của tài liệu
        Task<IReadOnlyList<DocumentPermissionDto>> GetDocumentPermissionsAsync(
            Guid documentId,
            CancellationToken cancellationToken = default);

        // Cấp hoặc cập nhật quyền cho User, Role hoặc Department
        Task<DocumentPermissionDto> GrantPermissionAsync(
            Guid documentId,
            Guid actorUserId,
            GrantDocumentPermissionRequest request,
            CancellationToken cancellationToken = default);

        // Thu hồi một bản ghi phân quyền khỏi tài liệu
        Task RevokePermissionAsync(
            Guid documentId,
            Guid permissionId,
            Guid actorUserId,
            CancellationToken cancellationToken = default);
    }
}