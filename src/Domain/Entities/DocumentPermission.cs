using System;
using Domain.Common;
using Domain.Enums;

namespace Domain.Entities
{
    public class DocumentPermission : AuditableEntity<Guid>
    {
        public Guid DocumentId { get; set; }
        public virtual Document Document { get; set; } = null!;

        public DocumentPermissionType PermissionType { get; set; }

        // Có thể gán cho 1 trong 3 đối tượng sau (hoặc kết hợp tùy nghiệp vụ)
        public Guid? UserId { get; set; }
        public virtual User? User { get; set; }

        public Guid? RoleId { get; set; }
        public virtual Role? Role { get; set; }

        public Guid? DepartmentId { get; set; }
        public virtual Department? Department { get; set; }

        public bool IsGranted { get; set; } = true;
        public DateTime? ExpiresAt { get; set; }
    }
}