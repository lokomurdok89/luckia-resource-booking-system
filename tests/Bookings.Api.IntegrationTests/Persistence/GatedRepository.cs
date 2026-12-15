using Bookings.Application.Abstractions.Persistence;
using Bookings.Domain;
using Bookings.Domain.Specifications;
using Bookings.Domain.ValueObjects;

namespace Bookings.Api.IntegrationTests.Persistence;

internal sealed class GatedRepository(IBookingRepository inner, ConfirmationGate gate) : IBookingRepository
{
    public Task<Booking?> GetByIdAsync(BookingId id, CancellationToken ct) => inner.GetByIdAsync(id, ct);

    public Task AddAsync(Booking booking, CancellationToken ct) => inner.AddAsync(booking, ct);

    public async Task<bool> AnyAsync(ConfirmedOverlappingBookingSpec spec, CancellationToken ct)
    {
        var overlaps = await inner.AnyAsync(spec, ct);
        if (!overlaps && gate.Resource == spec.ResourceId.Value)
            await gate.ArriveAsync(ct);
        return overlaps;
    }
}
