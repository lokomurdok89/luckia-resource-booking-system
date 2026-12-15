using Bookings.Domain.Exceptions;

namespace Bookings.Domain.ValueObjects;

public sealed record Customer
{
    public const int MaxNameLength = 100;
    public string Name { get; private set; } = null!;
    public Email Email { get; private set; } = null!;

    private Customer() { }

    public Customer(string name, Email email)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > MaxNameLength)
            throw new InvalidBookingValueException("customer.name", "booking.invalid_name", "El nombre debe tener entre 1 y 100 caracteres.");
        ArgumentNullException.ThrowIfNull(email);
        Name = name.Trim();
        Email = email;
    }
}
