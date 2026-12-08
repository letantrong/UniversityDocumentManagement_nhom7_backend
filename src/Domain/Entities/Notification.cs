using System;
using Domain.Common;
using Domain.Enums;

namespace Domain.Entities
{
    public class Notification : AuditableEntity<Guid>
    {
        public Guid RecipientUserId { get; set; }                    // Người nhận thông báo
        public virtual User RecipientUser { get; set; } = null!;

        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public NotificationType Type { get; set; }

        public bool IsRead { get; set; } = false;
        public DateTime? ReadAt { get; set; }

        public Guid? ReferenceId { get; set; }                       // Id tài liệu hoặc phiên QR liên quan
        public string? ReferenceType { get; set; }                   // Ví dụ: "Document", "QrSession"
    }
}