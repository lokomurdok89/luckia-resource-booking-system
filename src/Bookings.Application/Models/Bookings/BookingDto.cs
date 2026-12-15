using Bookings.Domain;

namespace Bookings.Application.Models.Bookings;

public sealed record BookingDto(Guid Id, string ResourceId, CustomerDto Customer,
    DateTimeOffset Start, DateTimeOffset End, string Status, DateTimeOffset CreatedAt,
    DateTimeOffset? ConfirmedAt, DateTimeOffset? CancelledAt)
{
    public static BookingDto From(Booking booking) => new(booking.Id.Value, booking.ResourceId.Value,
        new CustomerDto(booking.Customer.Name, booking.Customer.Email.Value), booking.Range.Start,
        booking.Range.End, booking.Status.ToString(), booking.CreatedAt, booking.ConfirmedAt, booking.CancelledAt);
}
