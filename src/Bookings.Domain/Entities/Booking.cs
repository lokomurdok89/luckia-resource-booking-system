using Bookings.Domain.Enums;
using Bookings.Domain.Events;
using Bookings.Domain.Exceptions;
using Bookings.Domain.ValueObjects;

namespace Bookings.Domain;

public sealed class Booking
{
    private readonly List<BookingEvent> events = [];

    private Booking() { }

    public BookingId Id { get; private set; } = null!;
    public ResourceId ResourceId { get; private set; } = null!;
    public Customer Customer { get; private set; } = null!;
    public DateRange Range { get; private set; } = null!;
    public BookingStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ConfirmedAt { get; private set; }
    public DateTimeOffset? CancelledAt { get; private set; }
    public IReadOnlyList<BookingEvent> DomainEvents => events.AsReadOnly();

    public static Booking Create(BookingId id, ResourceId resourceId, Customer customer,
        DateRange range, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(resourceId);
        ArgumentNullException.ThrowIfNull(customer);
        ArgumentNullException.ThrowIfNull(range);
        var now = DateRange.Normalize(clock.GetUtcNow());
        if (range.Start <= now)
            throw new InvalidBookingValueException("start", "booking.start_in_past", "El inicio debe ser futuro.");

        var booking = new Booking
        {
            Id = id, ResourceId = resourceId, Customer = customer, Range = range,
            CreatedAt = now, Status = BookingStatus.Pending
        };
        booking.events.Add(new BookingCreated(Guid.NewGuid(), id, now));
        return booking;
    }

    public void EnsureCanConfirm()
    {
        if (Status != BookingStatus.Pending)
            throw new InvalidTransitionException();
    }

    public void Confirm(bool hasOverlap, TimeProvider clock)
    {
        EnsureCanConfirm();
        if (hasOverlap)
            throw new BookingOverlapException();

        var now = DateRange.Normalize(clock.GetUtcNow());
        Status = BookingStatus.Confirmed;
        ConfirmedAt = now;
        events.Add(new BookingConfirmed(Guid.NewGuid(), Id, now, ResourceId, Range, Customer.Email));
    }

    public void Cancel(string? reason, TimeProvider clock)
    {
        if (Status is not (BookingStatus.Pending or BookingStatus.Confirmed))
            throw new InvalidTransitionException();

        var now = DateRange.Normalize(clock.GetUtcNow());
        Status = BookingStatus.Cancelled;
        CancelledAt = now;
        events.Add(new BookingCancelled(Guid.NewGuid(), Id, now, ResourceId, Range, Customer.Email,
            string.IsNullOrWhiteSpace(reason) ? null : reason.Trim()));
    }

    public void ClearDomainEvents() => events.Clear();
}
