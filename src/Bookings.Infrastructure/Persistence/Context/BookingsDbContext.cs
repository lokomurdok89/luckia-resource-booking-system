using Bookings.Domain;
using Bookings.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace Bookings.Infrastructure;

public sealed class BookingsDbContext(DbContextOptions<BookingsDbContext> options) : DbContext(options)
{
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.ApplyConfiguration(new BookingConfiguration());
        model.ApplyConfiguration(new OutboxMessageConfiguration());
    }
}
