using System;
using System.Threading;
using System.Threading.Tasks;
using Application.Common.Interfaces;
using Microsoft.AspNetCore.SignalR;
using WebApi.Hubs;

namespace WebApi.Services
{
    public class SignalRRealtimeNotificationService : IRealtimeNotificationService
    {
        private readonly IHubContext<DocumentWorkflowHub> _hubContext;

        public SignalRRealtimeNotificationService(IHubContext<DocumentWorkflowHub> hubContext)
        {
            _hubContext = hubContext;
        }

        public Task SendToUserAsync(
            Guid userId,
            string eventName,
            object payload,
            CancellationToken cancellationToken = default)
        {
            return _hubContext.Clients
                .Group(DocumentWorkflowHub.GetUserGroup(userId))
                .SendAsync(eventName, payload, cancellationToken);
        }

        public Task SendToDepartmentAsync(
            Guid departmentId,
            string eventName,
            object payload,
            CancellationToken cancellationToken = default)
        {
            return _hubContext.Clients
                .Group(DocumentWorkflowHub.GetDepartmentGroup(departmentId))
                .SendAsync(eventName, payload, cancellationToken);
        }

        public Task BroadcastAsync(
            string eventName,
            object payload,
            CancellationToken cancellationToken = default)
        {
            return _hubContext.Clients.All
                .SendAsync(eventName, payload, cancellationToken);
        }
    }
}