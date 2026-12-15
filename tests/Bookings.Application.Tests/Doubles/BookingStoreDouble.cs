using Bookings.Application.Abstractions.Persistence;
using Bookings.Domain;
using Bookings.Domain.Specifications;
using Bookings.Domain.ValueObjects;

namespace Bookings.Application.Tests.Doubles;

internal sealed class BookingStoreDouble(bool overlap) : IBookingRepository, IUnitOfWork
{
    public Booking Booking { get; } = Booking.Create(new BookingId(Guid.NewGuid()), new ResourceId("Room-A"),
        new Customer("Demo", new Email("demo@example.org")), new DateRange(FixedClock.Now.AddHours(10), FixedClock.Now.AddHours(11)), new FixedClock());
    public ConfirmedOverlappingBookingSpec? LastSpec { get; private set; }
    public int Commits { get; private set; }

    public Task<Booking?> GetByIdAsync(BookingId id, CancellationToken ct) =>
        Task.FromResult(id == Booking.Id ? Booking : null);

    public Task AddAsync(Booking booking, CancellationToken ct) => throw new NotSupportedException();

    public Task<bool> AnyAsync(ConfirmedOverlappingBookingSpec spec, CancellationToken ct)
    {
        LastSpec = spec;
        return Task.FromResult(overlap);
    }

    public Task SaveChangesAsync(CancellationToken ct)
    {
        Commits++;
        return Task.CompletedTask;
    }
}
