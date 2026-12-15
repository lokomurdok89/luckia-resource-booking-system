using System.Net.Http.Json;
using Bookings.Application.Models.Bookings;
using System.Net;
using Bookings.Api.IntegrationTests.Fixtures;
using Bookings.Contracts;
using Xunit;
using static Bookings.Api.IntegrationTests.Http.BookingHttpChecks;

namespace Bookings.Api.IntegrationTests.Http;

[Collection(BookingApiCollection.Name)]
public sealed class BookingsHttpTests(ApiFixture factory)
{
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
}
