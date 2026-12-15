using System.Net.Mail;

namespace Bookings.Domain;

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

public sealed record DateRange
{
    public DateTimeOffset Start { get; private set; }
    public DateTimeOffset End { get; private set; }

    private DateRange() { }

    public DateRange(DateTimeOffset start, DateTimeOffset end)
    {
        Start = Normalize(start);
        End = Normalize(end);
        if (Start >= End)
            throw new InvalidBookingValueException("end", "booking.invalid_range", "El fin debe ser posterior al inicio.");
    }

    public static DateTimeOffset Normalize(DateTimeOffset value)
    {
        // Match PostgreSQL timestamp resolution before checking boundaries.
        var ticks = value.UtcTicks;
        return new DateTimeOffset(ticks - ticks % 10, TimeSpan.Zero);
    }

    public bool Overlaps(DateRange other) => Start < other.End && End > other.Start;
}
