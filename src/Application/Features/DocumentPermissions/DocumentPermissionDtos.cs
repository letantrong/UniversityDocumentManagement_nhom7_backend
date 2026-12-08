using System;
using System.Collections.Generic;
using Domain.Enums;

namespace Application.Features.DocumentPermissions
{
    // Yêu cầu cấp quyền cho User, Role hoặc Department
    public sealed record GrantDocumentPermissionRequest(
        Guid? UserId,
        Guid? RoleId,
        Guid? DepartmentId,
        DocumentPermissionType PermissionType,
        bool IsGranted = true,
        DateTime? ExpiresAt = null);

    // Dữ liệu trả về của một bản ghi phân quyền
    public sealed record DocumentPermissionDto(
        Guid Id,
        Guid DocumentId,
        Guid? UserId,
        Guid? RoleId,
        Guid? DepartmentId,
        DocumentPermissionType PermissionType,
        bool IsGranted,
        DateTime? ExpiresAt,
        DateTime CreatedAt);

    // Tập quyền hiệu lực hiện tại của người dùng trên tài liệu
    public sealed record EffectiveDocumentPermissionsDto(
        Guid DocumentId,
        Guid UserId,
        IReadOnlyList<DocumentPermissionType> Permissions);
}