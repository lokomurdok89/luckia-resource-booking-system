using Bookings.Application.Abstractions.Persistence;
using Bookings.Domain;
using Bookings.Domain.Specifications;
using Bookings.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace Bookings.Infrastructure.Persistence.Repositories;

internal sealed class BookingRepository(BookingsDbContext db) : IBookingRepository
{
    public async Task<Booking?> GetByIdAsync(BookingId id, CancellationToken ct)
    {
        await db.Database.BeginTransactionAsync(ct);
        // Commands operating on the same ID serialize before deciding the next transition.
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM bookings WHERE id = {id.Value} FOR UPDATE", ct);
        return await db.Bookings.SingleOrDefaultAsync(x => x.Id == id, ct);
    }

    public async Task AddAsync(Booking booking, CancellationToken ct) => await db.Bookings.AddAsync(booking, ct);

    public Task<bool> AnyAsync(ConfirmedOverlappingBookingSpec spec, CancellationToken ct) =>
        db.Bookings.AnyAsync(spec.ToExpression(), ct);
}
