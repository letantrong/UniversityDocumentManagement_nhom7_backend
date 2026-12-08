using System;
using System.Threading;
using System.Threading.Tasks;
using Domain.Enums;

namespace Application.Common.Interfaces
{
    public interface IAuditLogService
    {
        Task LogAsync(
            AuditActionType actionType,
            string entityName,
            string? entityId,
            string? description = null,
            string? oldValues = null,
            string? newValues = null,
            Guid? actorUserId = null,
            CancellationToken cancellationToken = default);
    }
}