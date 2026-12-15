using Bookings.Application.Abstractions.Persistence;
using Bookings.Application.Features.Bookings.Events;
using Bookings.Domain;
using Bookings.Domain.Events;
using Bookings.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Bookings.Infrastructure.Persistence.Services;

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
