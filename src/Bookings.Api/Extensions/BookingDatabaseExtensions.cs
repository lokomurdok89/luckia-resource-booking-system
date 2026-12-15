using Bookings.Infrastructure;
using Bookings.Infrastructure.Persistence.Seeders;
using Microsoft.EntityFrameworkCore;

namespace Bookings.Api.Extensions;

internal static class BookingDatabaseExtensions
{
    internal static async Task InitializeBookingsDatabaseAsync(this WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BookingsDbContext>();
        var seed = app.Configuration.GetValue<bool>("Seed:Enabled");
        var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        var ct = app.Lifetime.ApplicationStopping;
        await db.Database.MigrateAsync(ct);
        if (seed)
            await BookingDemoSeeder.SeedAsync(db, clock, ct);
    }
}
