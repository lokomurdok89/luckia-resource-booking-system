using Npgsql;
using System.Net;
using Bookings.Api.IntegrationTests.Fixtures;
using Bookings.Contracts;
using Xunit;
using static Bookings.Api.IntegrationTests.Http.BookingHttpChecks;

namespace Bookings.Api.IntegrationTests.Persistence;

[Collection(BookingApiCollection.Name)]
public sealed class BookingConcurrencyTests(ApiFixture factory)
{
    [Fact]
    public async Task Simultaneous_overlapping_confirmations_reach_database_and_only_one_commits()
    {
        using var clientA = factory.CreateClient();
        using var clientB = factory.CreateClient();
        var resource = "Race-" + Guid.NewGuid().ToString("N");
        var a = await CreateAsync(clientA, resource, Start, Start.AddHours(1));
        var b = await CreateAsync(clientB, resource, Start.AddMinutes(30), Start.AddHours(2));
        factory.Gate.Resource = resource;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(25));
            var aTask = clientA.PostAsync($"/api/bookings/{a.Id}/confirm", null, timeout.Token);
            var bTask = clientB.PostAsync($"/api/bookings/{b.Id}/confirm", null, timeout.Token);
            await Task.WhenAll(aTask, bTask);
            using var aResult = await aTask;
            using var bResult = await bTask;

            Assert.Equal(2, factory.Gate.Arrivals);
            Assert.Equal(HttpStatusCode.OK, new[] { aResult.StatusCode, bResult.StatusCode }.Min());
            Assert.Equal(HttpStatusCode.Conflict, new[] { aResult.StatusCode, bResult.StatusCode }.Max());
            var aWon = aResult.StatusCode == HttpStatusCode.OK;
            await AssertProblemAsync(aWon ? bResult : aResult, HttpStatusCode.Conflict, "booking.overlap");
            var winner = aWon ? a.Id : b.Id;
            var loser = aWon ? b.Id : a.Id;
            Assert.Equal("Confirmed", (await GetAsync(clientA, winner)).Status);
            Assert.Equal("Pending", (await GetAsync(clientB, loser)).Status);
            Assert.Equal(BookingRoutes.Confirmed, Assert.Single(await factory.OutboxKeysAsync(winner)));
            Assert.Empty(await factory.OutboxKeysAsync(loser));
        }
        finally
        {
            factory.Gate.Resource = null;
        }
    }

    [Fact]
    public async Task Confirmation_waits_for_transaction_lock_on_its_resource()
    {
        using var client = factory.CreateClient();
        var resource = "Locked-" + Guid.NewGuid().ToString("N");
        var booking = await CreateAsync(client, resource, Start, Start.AddHours(1));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var ct = timeout.Token;
        await using var connection = new NpgsqlConnection(Environment.GetEnvironmentVariable("ConnectionStrings__Bookings"));
        await connection.OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await using var hold = new NpgsqlCommand("SELECT pg_advisory_xact_lock(hashtextextended($1, 0))", connection, transaction);
        hold.Parameters.Add(new NpgsqlParameter<string> { TypedValue = resource });
        await hold.ExecuteNonQueryAsync(ct);

        var confirmation = client.PostAsync($"/api/bookings/{booking.Id}/confirm", null, ct);
        await using var waiting = new NpgsqlCommand("""
            SELECT EXISTS (
                SELECT 1 FROM pg_locks
                WHERE locktype = 'advisory' AND NOT granted
                AND pg_backend_pid() = ANY(pg_blocking_pids(pid))
            )
            """, connection, transaction);
        while (await waiting.ExecuteScalarAsync(ct) is false)
        {
            Assert.False(confirmation.IsCompleted, "Confirmation completed without waiting for the resource lock.");
            await Task.Delay(50, ct);
        }

        Assert.Empty(await factory.OutboxKeysAsync(booking.Id));
        await transaction.CommitAsync(ct);
        using var response = await confirmation;
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(BookingRoutes.Confirmed, Assert.Single(await factory.OutboxKeysAsync(booking.Id)));
    }

    [Fact]
    public async Task Confirming_the_same_booking_concurrently_records_one_event()
    {
        using var first = factory.CreateClient();
        using var second = factory.CreateClient();
        var booking = await CreateAsync(first, "SameId-" + Guid.NewGuid().ToString("N"), Start, Start.AddHours(1));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var path = $"/api/bookings/{booking.Id}/confirm";
        var results = await Task.WhenAll(first.PostAsync(path, null, timeout.Token), second.PostAsync(path, null, timeout.Token));
        using var a = results[0];
        using var b = results[1];
        Assert.Single(results, x => x.StatusCode == HttpStatusCode.OK);
        await AssertProblemAsync(Assert.Single(results, x => x.StatusCode == HttpStatusCode.UnprocessableEntity),
            HttpStatusCode.UnprocessableEntity, "booking.invalid_transition");
        Assert.Equal(BookingRoutes.Confirmed, Assert.Single(await factory.OutboxKeysAsync(booking.Id)));
    }
}
