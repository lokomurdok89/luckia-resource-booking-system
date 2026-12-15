using Bookings.Application.Models.Bookings;
using MediatR;

namespace Bookings.Application.Features.Bookings.GetBookings;

public sealed record GetBookingsQuery(string? ResourceId, DateTimeOffset? From, DateTimeOffset? To,
    int Page = 1, int PageSize = 10, string Sort = "start") : IRequest<BookingPage>;
