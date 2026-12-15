using Bookings.Domain.Exceptions;

namespace Bookings.Domain.ValueObjects;

public sealed record ResourceId
{
    public string Value { get; }

    public ResourceId(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidBookingValueException("resourceId", "booking.invalid_resource", "El recurso es obligatorio.");
        Value = value.Trim();
    }
}
