using System;
using Domain.Enums;

namespace Application.Features.DocumentWorkflow
{
    public sealed record SubmitDocumentRequest(string? Note = null);

    public sealed record ApproveDocumentRequest(string? Note = null);

    public sealed record RejectDocumentRequest(string Reason, string? Note = null);

    public sealed record ArchiveDocumentRequest(string? Note = null);

    public sealed record DocumentWorkflowResultDto(
        Guid DocumentId,
        DocumentStatus PreviousStatus,
        DocumentStatus CurrentStatus,
        string? ReasonOrNote,
        Guid ActorUserId,
        DateTime ProcessedAt);
}