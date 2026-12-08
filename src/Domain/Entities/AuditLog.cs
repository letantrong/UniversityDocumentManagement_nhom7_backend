using System;
using Domain.Common;
using Domain.Enums;

namespace Domain.Entities
{
    public class AuditLog : AuditableEntity<Guid>
    {
        public Guid? ActorUserId { get; set; }                       // Người thực hiện (null nếu hệ thống/chưa xác thực)
        public string? ActorName { get; set; }
        public string? ActorEmail { get; set; }

        public AuditActionType ActionType { get; set; }
        public string EntityName { get; set; } = string.Empty;       // Ví dụ: "Document", "User", "QrReceptionSession"
        public string? EntityId { get; set; }                        // Khóa chính dạng chuỗi của bản ghi
        public string? Description { get; set; }
        public string? OldValues { get; set; }                       // JSON hoặc mô tả dữ liệu cũ
        public string? NewValues { get; set; }                       // JSON hoặc mô tả dữ liệu mới
        public string? IpAddress { get; set; }
        public DateTime OccurredAt { get; set; }
    }
}