namespace Bookings.Domain.Exceptions;

public sealed class BookingOverlapException()
    : BookingException("booking.overlap", "El recurso ya tiene una reserva confirmada en ese horario.");
