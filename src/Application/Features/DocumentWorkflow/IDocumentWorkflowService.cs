using System;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Features.DocumentWorkflow
{
    public interface IDocumentWorkflowService
    {
        Task<DocumentWorkflowResultDto> SubmitAsync(
            Guid documentId,
            Guid actorUserId,
            string? note = null,
            CancellationToken cancellationToken = default);

        Task<DocumentWorkflowResultDto> ApproveAsync(
            Guid documentId,
            Guid actorUserId,
            string? note = null,
            CancellationToken cancellationToken = default);

        Task<DocumentWorkflowResultDto> RejectAsync(
            Guid documentId,
            Guid actorUserId,
            string reason,
            string? note = null,
            CancellationToken cancellationToken = default);

        Task<DocumentWorkflowResultDto> ArchiveAsync(
            Guid documentId,
            Guid actorUserId,
            string? note = null,
            CancellationToken cancellationToken = default);
    }
}