using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using TecNM.Residency.Auth;

namespace TecNM.Residency.Notifications;

[Authorize]
public class NotificationHub(CentralSessionValidator validator) : Hub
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

        var context = Context;
        var user = context.User;
        if (user == null)
        {
            context.Abort();
            return;
        }

        _ = ConnectionSessionMonitor.RunAsync(
            ct => validator.IsValidAsync(user, ct), context.Abort,
            TimeSpan.FromSeconds(30), context.ConnectionAborted);
        await base.OnConnectedAsync();
    }
}
