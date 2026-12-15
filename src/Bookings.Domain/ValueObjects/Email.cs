using System.Net.Mail;
using Bookings.Domain.Exceptions;

namespace Bookings.Domain.ValueObjects;

public sealed record Email
{
    public string Value { get; }

    public Email(string value)
    {
        if (!IsValid(value))
            throw new InvalidBookingValueException("customer.email", "booking.invalid_email", "El email no es válido.");
        Value = value.Trim();
    }

    public static bool IsValid(string? value) =>
        !string.IsNullOrWhiteSpace(value) && MailAddress.TryCreate(value.Trim(), out var address)
        && string.Equals(value.Trim(), address.Address, StringComparison.Ordinal);
}
