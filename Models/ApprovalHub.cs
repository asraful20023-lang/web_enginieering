using Microsoft.AspNetCore.SignalR;
using System.Threading.Tasks;

namespace MealWeb.Hubs
{
    public class ApprovalHub : Hub
    {
        // Called from client to join a group (group per team/groupId)
        public Task JoinGroup(string groupName)
        {
            return Groups.AddToGroupAsync(Context.ConnectionId, groupName);
        }

        public Task LeaveGroup(string groupName)
        {
            return Groups.RemoveFromGroupAsync(Context.ConnectionId, groupName);
        }
    }
}