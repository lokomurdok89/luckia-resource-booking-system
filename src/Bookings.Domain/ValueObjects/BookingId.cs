using Bookings.Domain.Exceptions;

namespace Bookings.Domain.ValueObjects;

public sealed record BookingId
{
    public Guid Value { get; }

    public BookingId(Guid value)
    {
        if (value == Guid.Empty)
            throw new InvalidBookingValueException("id", "booking.invalid_id", "El identificador no es válido.");
        Value = value;
    }
}
