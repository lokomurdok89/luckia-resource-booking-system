using Microsoft.AspNetCore.SignalR;

namespace Bookings.Api.Realtime;

public sealed class BookingsHub : Hub
{
    internal const string Path = "/api/hubs/bookings";
}
