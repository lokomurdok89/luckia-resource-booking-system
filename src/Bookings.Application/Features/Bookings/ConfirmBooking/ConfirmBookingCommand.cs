using Bookings.Application.Models.Bookings;
using MediatR;

namespace Bookings.Application.Features.Bookings.ConfirmBooking;

public sealed record ConfirmBookingCommand(Guid Id) : IRequest<BookingDto>;
