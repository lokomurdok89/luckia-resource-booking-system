using Bookings.Application.Models.Bookings;
using MediatR;

namespace Bookings.Application.Features.Bookings.CreateBooking;

public sealed record CreateBookingCommand(string? ResourceId, CustomerDto? Customer,
    DateTimeOffset? Start, DateTimeOffset? End) : IRequest<BookingDto>;
