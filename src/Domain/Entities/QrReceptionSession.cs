using System;
using Domain.Common;
using Domain.Enums;

namespace Domain.Entities
{
    public class QrReceptionSession : AuditableEntity<Guid>
    {
        public string SessionCode { get; set; } = string.Empty;   // Mã phiên / mã QR
        public QrSessionStatus Status { get; set; } = QrSessionStatus.Open;

        public Guid StationId { get; set; }                        // Trạm tiếp nhận QR
        public virtual DocumentStation Station { get; set; } = null!;

        public Guid? DocumentId { get; set; }                        // Tài liệu gắn với phiên (nếu có)
        public virtual Document? Document { get; set; }

        public Guid? ScannedByUserId { get; set; }
        public DateTime? ScannedAt { get; set; }

        public Guid? ConfirmedByUserId { get; set; }
        public DateTime? ConfirmedAt { get; set; }

        public DateTime ExpiresAt { get; set; }                      // Thời điểm hết hạn phiên
        public string? Note { get; set; }
    }
}