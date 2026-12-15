using Bookings.Application.Abstractions.Persistence;
using Bookings.Application.Features.Bookings.GetBookings;
using Bookings.Application.Models.Bookings;
using Bookings.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace Bookings.Infrastructure.Persistence.Repositories;

internal sealed class BookingReadStore(BookingsDbContext db) : IBookingReadStore
{
    public async Task<BookingDto?> GetAsync(BookingId id, CancellationToken ct)
    {
        var booking = await db.Bookings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        return booking is null ? null : BookingDto.From(booking);
    }

    public async Task<BookingPage> ListAsync(GetBookingsQuery criteria, CancellationToken ct)
    {
        var query = db.Bookings.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(criteria.ResourceId))
        {
            var resource = new ResourceId(criteria.ResourceId);
            query = query.Where(x => x.ResourceId == resource);
        }
        if (criteria.From is { } from)
        {
            var utc = DateRange.Normalize(from);
            query = query.Where(x => x.Range.End > utc);
        }
        if (criteria.To is { } to)
        {
            var utc = DateRange.Normalize(to);
            query = query.Where(x => x.Range.Start < utc);
        }

        var count = await query.CountAsync(ct);
        var ordered = criteria.Sort == "-start" ? query.OrderByDescending(x => x.Range.Start)
            : query.OrderBy(x => x.Range.Start);

        var items = await ordered.ThenBy(x => x.Id).Skip((criteria.Page - 1) * criteria.PageSize)
            .Take(criteria.PageSize).ToListAsync(ct);
        return new BookingPage(items.Select(BookingDto.From).ToArray(), criteria.Page, criteria.PageSize, count);
    }
}
