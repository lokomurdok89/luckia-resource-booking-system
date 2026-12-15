using Bookings.Application.Models.Bookings;
using MediatR;

namespace Bookings.Application.Features.Bookings.CancelBooking;

public sealed record CancelBookingCommand(Guid Id, string? Reason) : IRequest<BookingDto>;
