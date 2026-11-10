using System.Security.Claims;
using Mediator;
using Microsoft.AspNetCore.SignalR;
using Musify.Application.PlayBack;

namespace Musify.Api.PlayBack
{
    public sealed class PlayBackHub(IMediator mediator) : Hub
    {
        public static string UserGroup(long userId) => $"playback-user-{userId}";

        public override async Task OnConnectedAsync()
        {
            var userId = GetRequiredUserId();

            await Groups.AddToGroupAsync(
                Context.ConnectionId,
                UserGroup(userId),
                Context.ConnectionAborted);

            var snapshot = await mediator.Send(
                new GetPlayBackSnapshotQuery(userId),
                Context.ConnectionAborted);

            await Clients.Caller.SendAsync(
                "QueueSnapshot",
                PlayBackResponseMapper.ToResponse(snapshot),
                Context.ConnectionAborted);

            await base.OnConnectedAsync();
        }

        long GetRequiredUserId()
        {
            var rawUserId = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);

            if (long.TryParse(rawUserId, out var userId) && userId != 0)
                return userId;

            throw new HubException("The authenticated user ID claim is missing or invalid.");
        }
    }
}
