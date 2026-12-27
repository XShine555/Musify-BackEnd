using System.Runtime.CompilerServices;
using System.Security.Claims;
using Mediator;
using Microsoft.AspNetCore.SignalR;
using Musify.Api.Authentication;
using Musify.Api.DataTransferObjects.PlayBack;
using Musify.Application.PlayBack;
using Musify.Application.Shared.Results;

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

        public async Task RegisterDevice(RegisterPlayBackDeviceRequest request)
        {
            var result = await mediator.Send(
                new RegisterPlayBackDeviceCommand(GetRequiredUserId(), request.DeviceId, request.Name, request.Type),
                Context.ConnectionAborted);

            ThrowIfError(result);
        }

        public async Task Heartbeat(Guid deviceId)
        {
            var result = await mediator.Send(
                new RefreshPlayBackDevicePresenceCommand(GetRequiredUserId(), deviceId),
                Context.ConnectionAborted);

            ThrowIfError(result);
        }

        public async Task UnregisterDevice(Guid deviceId)
        {
            var result = await mediator.Send(
                new UnregisterPlayBackDeviceCommand(GetRequiredUserId(), deviceId),
                Context.ConnectionAborted);

            ThrowIfError(result);
        }

        static void ThrowIfError<TResult>(TResult result)
            where TResult : IUnion
        {
            if (result.Value is IAppError error)
                throw new HubException(error.Description);
        }

        long GetRequiredUserId()
        {
            var rawUserId = Context.User?.FindFirstValue(OidcClaimTypes.Subject);

            if (long.TryParse(rawUserId, out var userId) && userId != 0)
                return userId;

            throw new HubException("The authenticated user ID claim is missing or invalid.");
        }
    }
}
