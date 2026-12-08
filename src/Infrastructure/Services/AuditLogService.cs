using System;
using System.Threading;
using System.Threading.Tasks;
using Application.Common.Interfaces;
using Domain.Entities;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Services
{
    public class AuditLogService : IAuditLogService
    {
        private readonly IApplicationDbContext _dbContext;

        public AuditLogService(IApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task LogAsync(
            AuditActionType actionType,
            string entityName,
            string? entityId,
            string? description = null,
            string? oldValues = null,
            string? newValues = null,
            Guid? actorUserId = null,
            CancellationToken cancellationToken = default)
        {
            string? actorName = null;
            string? actorEmail = null;

            if (actorUserId.HasValue)
            {
                var actor = await _dbContext.Users
                    .AsNoTracking()
                    .FirstOrDefaultAsync(u => u.Id == actorUserId.Value, cancellationToken);

                if (actor is not null)
                {
                    actorName = actor.FullName;
                    actorEmail = actor.Email;
                }
            }

            var log = new AuditLog
            {
                Id = Guid.NewGuid(),
                ActorUserId = actorUserId,
                ActorName = actorName,
                ActorEmail = actorEmail,
                ActionType = actionType,
                EntityName = entityName,
                EntityId = entityId,
                Description = description,
                OldValues = oldValues,
                NewValues = newValues,
                OccurredAt = DateTime.UtcNow
            };

            _dbContext.AuditLogs.Add(log);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}