using Bookings.Domain;

namespace Bookings.Application;

public interface IBookingRepository
{
    Task<Booking?> GetByIdAsync(BookingId id, CancellationToken ct);
    Task AddAsync(Booking booking, CancellationToken ct);
    Task<bool> AnyAsync(ConfirmedOverlappingBookingSpec spec, CancellationToken ct);
}

public interface IBookingReadStore
{
    Task<BookingDto?> GetAsync(BookingId id, CancellationToken ct);
    Task<BookingPage> ListAsync(GetBookingsQuery criteria, CancellationToken ct);
}

public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken ct);
}

public interface ICorrelationContext
{
    string CorrelationId { get; }
}

public sealed record BookingIntegrationData(Guid EventId, DateTimeOffset OccurredAtUtc,
    string CorrelationId, Guid BookingId, string ResourceId, DateTimeOffset Start,
    DateTimeOffset End, string CustomerEmail);

public interface IBookingEventOutbox
{
    void AddConfirmed(BookingIntegrationData data);
    void AddCancelled(BookingIntegrationData data, string? reason);
}
