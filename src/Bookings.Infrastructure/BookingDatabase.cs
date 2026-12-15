using Bookings.Domain;
using Microsoft.EntityFrameworkCore;

namespace Bookings.Infrastructure;

public static class BookingDatabase
{
    private static readonly BookingId DemoConfirmed = new(Guid.Parse("f3571771-b787-4154-8002-1d2251bcfa66"));
    private static readonly BookingId DemoOverlapping = new(Guid.Parse("f3571771-b787-4154-8002-1d2251bcfa67"));
    private static readonly BookingId DemoAdjacent = new(Guid.Parse("f3571771-b787-4154-8002-1d2251bcfa68"));

    public static async Task InitializeAsync(BookingsDbContext db, bool seed, TimeProvider clock, CancellationToken ct)
    {
        await db.Database.MigrateAsync(ct);
        if (!seed || await db.Bookings.AnyAsync(x => x.Id == DemoConfirmed, ct))
            return;

        var start = new DateTimeOffset(clock.GetUtcNow().UtcDateTime.Date.AddDays(1).AddHours(10), TimeSpan.Zero);
        var demo = new Customer("Cliente de demostración", new Email("demo@example.org"));
        var room = new ResourceId("Room-A");
        var confirmed = Booking.Create(DemoConfirmed, room, demo, new DateRange(start, start.AddHours(1)), clock);
        confirmed.Confirm(false, clock);

        db.Bookings.AddRange(confirmed,
            Booking.Create(DemoOverlapping, room, demo, new DateRange(start.AddMinutes(30), start.AddMinutes(90)), clock),
            Booking.Create(DemoAdjacent, room, demo, new DateRange(start.AddHours(1), start.AddHours(2)), clock));
        await db.SaveChangesAsync(ct);
    }
}
