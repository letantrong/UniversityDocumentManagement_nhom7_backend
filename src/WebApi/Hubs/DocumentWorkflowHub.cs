using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace WebApi.Hubs
{
    [Authorize]
    public class DocumentWorkflowHub : Hub
    {
        public static string GetUserGroup(Guid userId) => $"user:{userId}";
        public static string GetDepartmentGroup(Guid departmentId) => $"department:{departmentId}";

        public override async Task OnConnectedAsync()
        {
            var httpContext = Context.GetHttpContext();

            if (Guid.TryParse(Context.UserIdentifier, out var userId) ||
                Guid.TryParse(Context.User?.FindFirstValue(ClaimTypes.NameIdentifier), out userId))
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, GetUserGroup(userId));
            }

            var deptQuery = httpContext?.Request.Query["departmentId"].ToString();
            if (Guid.TryParse(deptQuery, out var departmentId))
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, GetDepartmentGroup(departmentId));
            }

            await base.OnConnectedAsync();
        }

        public async Task JoinDepartmentGroup(Guid departmentId)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, GetDepartmentGroup(departmentId));
        }

        public async Task LeaveDepartmentGroup(Guid departmentId)
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, GetDepartmentGroup(departmentId));
        }
    }
}