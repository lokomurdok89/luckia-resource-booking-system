namespace Bookings.Domain;

public abstract class BookingException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

public sealed class InvalidTransitionException()
    : BookingException("booking.invalid_transition", "La transición no está permitida.");

public sealed class BookingOverlapException()
    : BookingException("booking.overlap", "El recurso ya tiene una reserva confirmada en ese horario.");

public sealed class InvalidBookingValueException(string field, string code, string message)
    : BookingException(code, message)
{
    public string Field { get; } = field;
}
