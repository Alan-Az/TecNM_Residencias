using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace TecNM.Residency.Notifications;

[Authorize]
public class NotificationHub : Hub
{
    public override async Task OnConnectedAsync()
    {
        var userId = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!string.IsNullOrWhiteSpace(userId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"user:{userId}");
        }

        var roles = Context.User?.FindAll(ClaimTypes.Role)
            .Select(c => c.Value.Trim().ToLowerInvariant())
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Distinct();

        if (roles != null)
        {
            foreach (var role in roles)
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, $"role:{role}");
            }
        }

        await base.OnConnectedAsync();
    }
}
