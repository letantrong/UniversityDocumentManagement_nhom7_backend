using System;
using Domain.Common;
using Domain.Enums;

namespace Domain.Entities
{
    public class Document : AuditableEntity<Guid>
    {
        public string Code { get; set; } = string.Empty;            // Mã văn bản / tài liệu
        public string Title { get; set; } = string.Empty;           // Tiêu đề tài liệu
        public string? Summary { get; set; }                        // Tóm tắt nội dung
        public DocumentStatus Status { get; set; } = DocumentStatus.Draft;

        public Guid DepartmentId { get; set; }                      // Khoa / phòng ban sở hữu
        public virtual Department Department { get; set; } = null!;

        public Guid? StationId { get; set; }                        // Trạm tiếp nhận (nếu liên kết)
        public virtual DocumentStation? Station { get; set; }

        public Guid SubmittedByUserId { get; set; }                 // Người trình / tạo tài liệu
        public Guid? ReviewedByUserId { get; set; }                 // Người duyệt / từ chối
        public DateTime? SubmittedAt { get; set; }                  // Thời điểm trình duyệt
        public DateTime? ReviewedAt { get; set; }                   // Thời điểm phê duyệt / từ chối
        public DateTime? ArchivedAt { get; set; }                   // Thời điểm lưu trữ
        public string? RejectionReason { get; set; }                // Lý do từ chối (nếu bị Reject)

        public bool CanTransitionTo(DocumentStatus targetStatus) => (Status, targetStatus) switch
        {
            (DocumentStatus.Draft, DocumentStatus.Pending) => true,
            (DocumentStatus.Pending, DocumentStatus.Approved) => true,
            (DocumentStatus.Pending, DocumentStatus.Rejected) => true,
            (DocumentStatus.Rejected, DocumentStatus.Draft) => true,
            (DocumentStatus.Approved, DocumentStatus.Archived) => true,
            _ => false
        };

        public void Submit(Guid actorUserId, DateTime now)
        {
            EnsureCanTransitionTo(DocumentStatus.Pending);
            Status = DocumentStatus.Pending;
            SubmittedByUserId = SubmittedByUserId == Guid.Empty ? actorUserId : SubmittedByUserId;
            SubmittedAt = now;
            RejectionReason = null;
        }

        public void Approve(Guid reviewerUserId, DateTime now)
        {
            EnsureCanTransitionTo(DocumentStatus.Approved);
            Status = DocumentStatus.Approved;
            ReviewedByUserId = reviewerUserId;
            ReviewedAt = now;
            RejectionReason = null;
        }

        public void Reject(Guid reviewerUserId, string reason, DateTime now)
        {
            EnsureCanTransitionTo(DocumentStatus.Rejected);
            Status = DocumentStatus.Rejected;
            ReviewedByUserId = reviewerUserId;
            ReviewedAt = now;
            RejectionReason = reason;
        }

        public void Archive(DateTime now)
        {
            EnsureCanTransitionTo(DocumentStatus.Archived);
            Status = DocumentStatus.Archived;
            ArchivedAt = now;
        }

        private void EnsureCanTransitionTo(DocumentStatus targetStatus)
        {
            if (!CanTransitionTo(targetStatus))
            {
                throw new InvalidOperationException(
                    $"Không thể chuyển trạng thái tài liệu từ {Status} sang {targetStatus}.");
            }
        }
    }
}