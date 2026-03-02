using Microsoft.AspNetCore.SignalR;
using System.Threading.Tasks;

namespace MealWeb.Hubs
{
    // Simple hub — clients call JoinGroup/LeaveGroup to join their group channel.
    public class MealsHub : Hub
    {
        // client calls: connection.invoke("JoinGroup", "group-123")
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