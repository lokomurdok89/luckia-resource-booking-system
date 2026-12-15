namespace Bookings.Domain.Exceptions;

public sealed class InvalidTransitionException()
    : BookingException("booking.invalid_transition", "La transición no está permitida.");
