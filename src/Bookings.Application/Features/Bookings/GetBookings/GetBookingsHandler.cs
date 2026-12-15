using Bookings.Application.Abstractions.Persistence;
using Bookings.Application.Models.Bookings;
using MediatR;

namespace Bookings.Application.Features.Bookings.GetBookings;

internal sealed class GetBookingsHandler(IBookingReadStore store) : IRequestHandler<GetBookingsQuery, BookingPage>
{
    public Task<BookingPage> Handle(GetBookingsQuery request, CancellationToken ct) => store.ListAsync(request, ct);
}
