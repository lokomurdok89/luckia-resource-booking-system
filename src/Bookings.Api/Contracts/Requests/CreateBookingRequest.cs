using Bookings.Application.Models.Bookings;

namespace Bookings.Api.Contracts.Requests;

public sealed record CreateBookingRequest(string? ResourceId, CustomerDto? Customer, DateTimeOffset? Start, DateTimeOffset? End);
