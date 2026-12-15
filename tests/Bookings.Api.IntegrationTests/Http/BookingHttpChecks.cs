using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Bookings.Application.Models.Bookings;
using Xunit;

namespace Bookings.Api.IntegrationTests.Http;

internal static class BookingHttpChecks
{
    internal static readonly DateTimeOffset Start = new(DateTime.UtcNow.Date.AddDays(2).AddHours(10), TimeSpan.Zero);

    internal static async Task<BookingDto> CreateAsync(HttpClient client, string resource, DateTimeOffset start, DateTimeOffset end)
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

    internal static async Task<BookingDto> GetAsync(HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<BookingDto>($"/api/bookings/{id}"))!;

    internal static async Task<BookingDto> ReadBookingAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<BookingDto>())!;

    internal static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode expected, string code, params string[] fields)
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
