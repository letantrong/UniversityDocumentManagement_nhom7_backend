using System;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Common.Interfaces
{
    public interface IRealtimeNotificationService
    {
        Task SendToUserAsync(
            Guid userId,
            string eventName,
            object payload,
            CancellationToken cancellationToken = default);

        Task SendToDepartmentAsync(
            Guid departmentId,
            string eventName,
            object payload,
            CancellationToken cancellationToken = default);

        Task BroadcastAsync(
            string eventName,
            object payload,
            CancellationToken cancellationToken = default);
    }
}