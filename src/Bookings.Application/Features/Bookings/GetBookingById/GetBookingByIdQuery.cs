using Bookings.Application.Models.Bookings;
using MediatR;

namespace Bookings.Application.Features.Bookings.GetBookingById;

public sealed record GetBookingByIdQuery(Guid Id) : IRequest<BookingDto>;
