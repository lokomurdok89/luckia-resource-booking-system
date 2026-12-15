using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Bookings.Application;
using Bookings.Contracts;
using Npgsql;
using Xunit;

namespace Bookings.Api.IntegrationTests;

public sealed class BookingsHttpTests(ApiFixture factory) : IClassFixture<ApiFixture>
{
    private static readonly DateTimeOffset Start = new(DateTime.UtcNow.Date.AddDays(2).AddHours(10), TimeSpan.Zero);

    [Fact]
    public async Task Confirm_publishes_v1_and_conflicts_do_not_change_state_or_create_events()
    {
        using var client = factory.CreateClient();
        await using var observer = await factory.ObserveAsync();
        var resource = "Room-A-" + Guid.NewGuid().ToString("N");
        var main = await CreateAsync(client, resource, Start, Start.AddHours(1));
        var other = await CreateAsync(client, resource, Start.AddMinutes(30), Start.AddMinutes(90));
        var adjacent = await CreateAsync(client, resource, Start.AddHours(1), Start.AddHours(2));

        var list = await client.GetFromJsonAsync<BookingPage>("/api/bookings?resourceId=" + resource);
        Assert.Equal(3, list!.TotalCount);
        Assert.Equal(main.Id, list.Items[0].Id);

        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/bookings/{main.Id}/confirm");
        request.Headers.Add("X-Correlation-Id", "integration-confirm");
        using var confirmed = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        Assert.Equal("Confirmed", (await ReadBookingAsync(confirmed)).Status);

        var evt = await observer.WaitForAsync<BookingConfirmedV1>(BookingRoutes.Confirmed, main.Id);
        Assert.NotEqual(Guid.Empty, evt.Message.EventId);
        Assert.Equal(evt.Message.EventId.ToString(), evt.MessageId);
        Assert.Equal("integration-confirm", confirmed.Headers.GetValues("X-Correlation-Id").Single());
        Assert.Equal("integration-confirm", evt.CorrelationId);
        Assert.Equal(evt.CorrelationId, evt.Message.CorrelationId);
        Assert.Equal(resource, evt.Message.ResourceId);
        Assert.Equal(Start, evt.Message.Start);
        Assert.Equal(Start.AddHours(1), evt.Message.End);
        Assert.Equal("demo@example.org", evt.Message.CustomerEmail);

        using var conflict = await client.PostAsync($"/api/bookings/{other.Id}/confirm", null);
        await AssertProblemAsync(conflict, HttpStatusCode.Conflict, "booking.overlap");
        Assert.Equal("Pending", (await GetAsync(client, other.Id)).Status);
        Assert.Empty(await factory.OutboxKeysAsync(other.Id));

        using var adjacentResponse = await client.PostAsync($"/api/bookings/{adjacent.Id}/confirm", null);
        Assert.Equal(HttpStatusCode.OK, adjacentResponse.StatusCode);

        using var cancellation = await client.PostAsJsonAsync($"/api/bookings/{main.Id}/cancel", new { reason = "Cambio de planes" });
        Assert.Equal(HttpStatusCode.OK, cancellation.StatusCode);
        Assert.Equal("Cancelled", (await ReadBookingAsync(cancellation)).Status);
        var cancelled = await observer.WaitForAsync<BookingCancelledV1>(BookingRoutes.Cancelled, main.Id);
        Assert.Equal("Cambio de planes", cancelled.Message.Reason);

        using var invalid = await client.PostAsync($"/api/bookings/{main.Id}/cancel", null);
        await AssertProblemAsync(invalid, HttpStatusCode.UnprocessableEntity, "booking.invalid_transition");
        Assert.Equal("Cancelled", (await GetAsync(client, main.Id)).Status);
        Assert.Equal(new[] { BookingRoutes.Confirmed, BookingRoutes.Cancelled }, await factory.OutboxKeysAsync(main.Id));
    }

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

    [Fact]
    public async Task Validates_fields_and_filters_ranges_before_paging()
    {
        using var client = factory.CreateClient();
        using var invalid = await client.PostAsJsonAsync("/api/bookings", new
        {
            resourceId = "Room-A",
            customer = new { name = "", email = "wrong" },
            start = DateTimeOffset.UtcNow.AddMinutes(-5),
            end = DateTimeOffset.UtcNow.AddMinutes(-10)
        });
        await AssertProblemAsync(invalid, HttpStatusCode.BadRequest, "validation.failed", "start", "end", "customer.name", "customer.email");

        using var noOffset = await client.PostAsJsonAsync("/api/bookings", new
        {
            resourceId = "Room-A", customer = new { name = "Demo", email = "demo@example.org" },
            start = "2035-01-02T10:00", end = "2035-01-02T11:00Z"
        });
        await AssertProblemAsync(noOffset, HttpStatusCode.BadRequest, "validation.failed", "start");

        var resource = "Filter-" + Guid.NewGuid().ToString("N");
        await CreateAsync(client, resource, Start.AddHours(-1), Start);
        var first = await CreateAsync(client, resource, Start.ToOffset(TimeSpan.FromHours(-3)), Start.AddHours(1));
        var second = await CreateAsync(client, resource, Start.AddMinutes(45), Start.AddHours(2));
        await CreateAsync(client, "Other-" + resource, Start, Start.AddHours(1));
        Assert.Equal(TimeSpan.Zero, first.Start.Offset);

        var resourceQuery = "/api/bookings?resourceId=" + resource;
        var bounds = $"&from={Date(Start)}&to={Date(Start.AddHours(1))}";
        var page = await client.GetFromJsonAsync<BookingPage>(resourceQuery + bounds + "&page=2&pageSize=1&sort=-start");
        Assert.Equal(2, page!.TotalCount);
        Assert.Equal(2, page.Page);
        Assert.Equal(1, page.PageSize);
        Assert.Equal(first.Id, Assert.Single(page.Items).Id);

        var lower = await client.GetFromJsonAsync<BookingPage>(resourceQuery + $"&from={Date(Start.AddHours(1))}");
        Assert.Equal(second.Id, Assert.Single(lower!.Items).Id);
        var upper = await client.GetFromJsonAsync<BookingPage>(resourceQuery + $"&to={Date(Start.AddMinutes(45))}");
        Assert.Equal(2, upper!.TotalCount);

        using var unknown = await client.GetAsync($"/api/bookings/{Guid.NewGuid()}");
        await AssertProblemAsync(unknown, HttpStatusCode.NotFound, "booking.not_found");
    }

    private static string Date(DateTimeOffset date) => Uri.EscapeDataString(date.ToString("O"));

    private static async Task<BookingDto> CreateAsync(HttpClient client, string resource, DateTimeOffset start, DateTimeOffset end)
    {
        using var response = await client.PostAsJsonAsync("/api/bookings", new
        {
            resourceId = resource,
            customer = new { name = "Demo", email = "demo@example.org" },
            start,
            end
        });
        Assert.True(response.StatusCode == HttpStatusCode.Created,
            $"Expected 201, got {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        var booking = await ReadBookingAsync(response);
        Assert.Equal($"/api/bookings/{booking.Id}", response.Headers.Location!.AbsolutePath);
        Assert.Equal("Pending", booking.Status);
        return booking;
    }

    private static async Task<BookingDto> GetAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<BookingDto>($"/api/bookings/{id}"))!;

    private static async Task<BookingDto> ReadBookingAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<BookingDto>())!;

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode expected, string code, params string[] fields)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected, $"Expected {(int)expected}, got {(int)response.StatusCode}: {body}");
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var problem = JsonDocument.Parse(body);
        Assert.Equal(code, problem.RootElement.GetProperty("code").GetString());
        foreach (var field in fields)
            Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty(field, out _), $"Missing {field}: {body}");
    }
}
