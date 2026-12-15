using Bookings.Application;
using Bookings.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Bookings.Infrastructure;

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

internal sealed class BookingUnitOfWork(BookingsDbContext db, BookingDomainEventHandler eventHandler) : IUnitOfWork
{
    public const string ExclusionConstraint = "bookings_confirmed_no_overlap";

    public async Task SaveChangesAsync(CancellationToken ct)
    {
        var changed = db.ChangeTracker.Entries<Booking>().Where(x => x.Entity.DomainEvents.Count > 0)
            .Select(x => x.Entity).ToArray();
        foreach (var domainEvent in changed.SelectMany(x => x.DomainEvents))
        {
            if (domainEvent is BookingConfirmed confirmed)
            {
                // Distinct rows can both pass the overlap check; concurrent GiST inserts can deadlock.
                var resource = confirmed.ResourceId.Value;
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"SELECT pg_advisory_xact_lock(hashtextextended({resource}, 0))", ct);
            }
            eventHandler.Handle(domainEvent);
        }

        try
        {
            await db.SaveChangesAsync(ct);
            if (db.Database.CurrentTransaction is { } transaction)
                await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ExclusionViolation, ConstraintName: ExclusionConstraint })
        {
            throw new BookingOverlapException();
        }

        foreach (var booking in changed)
            booking.ClearDomainEvents();
    }
}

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
