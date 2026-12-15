using Bookings.Application.Features.Bookings.GetBookings;
using Bookings.Application.Models.Bookings;
using Bookings.Domain.ValueObjects;

namespace Bookings.Application.Abstractions.Persistence;

public interface IBookingReadStore
{
    Task<BookingDto?> GetAsync(BookingId id, CancellationToken ct);
    Task<BookingPage> ListAsync(GetBookingsQuery criteria, CancellationToken ct);
}
