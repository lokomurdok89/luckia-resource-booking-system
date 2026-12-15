namespace Bookings.Domain.Exceptions;

public abstract class BookingException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}
