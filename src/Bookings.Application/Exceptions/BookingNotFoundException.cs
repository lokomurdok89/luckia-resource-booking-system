using Bookings.Domain.Exceptions;

namespace Bookings.Application.Exceptions;

public sealed class BookingNotFoundException()
    : BookingException("booking.not_found", "No se encontró la reserva.");
