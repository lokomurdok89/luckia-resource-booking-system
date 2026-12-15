namespace Bookings.Domain.Exceptions;

public sealed class InvalidBookingValueException(string field, string code, string message)
    : BookingException(code, message)
{
    public string Field { get; } = field;
}
