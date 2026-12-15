using Bookings.Domain;
using Bookings.Domain.Specifications;
using Bookings.Domain.ValueObjects;

namespace Bookings.Application.Abstractions.Persistence;

public interface IBookingRepository
{
    Task<Booking?> GetByIdAsync(BookingId id, CancellationToken ct);
    Task AddAsync(Booking booking, CancellationToken ct);
    Task<bool> AnyAsync(ConfirmedOverlappingBookingSpec spec, CancellationToken ct);
}
