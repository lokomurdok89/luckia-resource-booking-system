using System.Text.Json;
using Bookings.Api.IntegrationTests.Fixtures;
using Bookings.Contracts;
using Bookings.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Bookings.Api.IntegrationTests.Messaging;

[Collection(BookingApiCollection.Name)]
public sealed class OutboxRejectionTests(ApiFixture factory)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task Unroutable_event_defers_only_its_booking_then_retries_in_order_on_the_same_host()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BookingsDbContext>();
        await using var observer = await factory.ObserveAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        var ct = timeout.Token;
        factory.Clock.Freeze();
        var now = factory.Clock.GetUtcNow();
        var blockedBooking = Guid.NewGuid();
        var healthyBooking = Guid.NewGuid();
        var markerBooking = Guid.NewGuid();
        var rejected = Confirmed(blockedBooking, now.AddSeconds(-4));
        var next = new BookingCancelledV1(Guid.NewGuid(), now.AddSeconds(-3), rejected.CorrelationId,
            blockedBooking, rejected.ResourceId, rejected.Start, rejected.End, rejected.CustomerEmail, null);
        var healthy = Confirmed(healthyBooking, now.AddSeconds(-2));
        var marker = Confirmed(markerBooking, now.AddSeconds(-1));

        try
        {
            await using (var transaction = await db.Database.BeginTransactionAsync(ct))
            {
                // This key has no binding to either the worker queue or the broker observer.
                await InsertAsync(db, rejected.EventId, blockedBooking, rejected.OccurredAtUtc, rejected.CorrelationId,
                    "unroutable." + rejected.EventId.ToString("N"), rejected, ct);
                await InsertAsync(db, next.EventId, blockedBooking, next.OccurredAtUtc,
                    next.CorrelationId, BookingRoutes.Cancelled, next, ct);
                await InsertAsync(db, healthy.EventId, healthyBooking, healthy.OccurredAtUtc,
                    healthy.CorrelationId, BookingRoutes.Confirmed, healthy, ct);
                await transaction.CommitAsync(ct);
            }

            var published = await observer.WaitForAsync<BookingConfirmedV1>(BookingRoutes.Confirmed, healthyBooking);
            Assert.Equal(healthy.EventId, published.Message.EventId);
            await AssertPendingAsync(db, blockedBooking, ct);

            await RepairRouteAsync(db, rejected.EventId, ct);
            await InsertAsync(db, marker.EventId, markerBooking, marker.OccurredAtUtc,
                marker.CorrelationId, BookingRoutes.Confirmed, marker, ct);
            await observer.WaitForAsync<BookingConfirmedV1>(BookingRoutes.Confirmed, markerBooking);
            await AssertPendingAsync(db, blockedBooking, ct);

            factory.Clock.Advance(TimeSpan.FromSeconds(31));
            var recovered = await observer.WaitForAsync<BookingConfirmedV1>(BookingRoutes.Confirmed, blockedBooking);
            var following = await observer.WaitForAsync<BookingCancelledV1>(BookingRoutes.Cancelled, blockedBooking);
            Assert.Equal(rejected, recovered.Message);
            Assert.Equal(next, following.Message);
        }
        finally
        {
            factory.Clock.Resume();
            // Do not leave an unroutable event behind in the shared integration database on a failed assertion.
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await RepairRouteAsync(db, rejected.EventId, cleanup.Token);
        }
    }

    private static BookingConfirmedV1 Confirmed(Guid bookingId, DateTimeOffset occurredAt) =>
        new(Guid.NewGuid(), occurredAt, "outbox-rejection-test", bookingId, "Room-A",
            occurredAt.AddDays(1), occurredAt.AddDays(1).AddHours(1), "demo@example.org");

    private static Task<int> InsertAsync<T>(BookingsDbContext db, Guid eventId, Guid bookingId,
        DateTimeOffset occurredAt, string correlationId, string route, T message, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO outbox_messages (event_id, booking_id, occurred_at_utc, correlation_id, routing_key, payload)
            VALUES ({eventId}, {bookingId}, {occurredAt}, {correlationId}, {route}, CAST({JsonSerializer.Serialize(message, Json)} AS jsonb))
            """, ct);

    private static async Task AssertPendingAsync(BookingsDbContext db, Guid bookingId, CancellationToken ct)
    {
        var processed = await db.Outbox.Where(message => message.BookingId == bookingId)
            .Select(message => message.ProcessedAtUtc).ToArrayAsync(ct);
        Assert.Equal(2, processed.Length);
        Assert.All(processed, timestamp => Assert.Null(timestamp));
    }

    private static Task<int> RepairRouteAsync(BookingsDbContext db, Guid eventId, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE outbox_messages SET routing_key = {BookingRoutes.Confirmed} WHERE event_id = {eventId}
            """, ct);
}
