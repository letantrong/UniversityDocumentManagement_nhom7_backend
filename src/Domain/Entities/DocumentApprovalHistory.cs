using System;
using Domain.Common;
using Domain.Enums;

namespace Domain.Entities
{
    public class DocumentApprovalHistory : AuditableEntity<Guid>
    {
        public Guid DocumentId { get; set; }
        public virtual Document Document { get; set; } = null!;

        public AuditActionType Action { get; set; }
        public DocumentStatus FromStatus { get; set; }
        public DocumentStatus ToStatus { get; set; }

        public Guid ActorUserId { get; set; }
        public DateTime ActionAt { get; set; }
        public string? Reason { get; set; }
        public string? Note { get; set; }
    }
}