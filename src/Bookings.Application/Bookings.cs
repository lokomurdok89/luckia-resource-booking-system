using Bookings.Domain;
using MediatR;

namespace Bookings.Application;

public sealed record CustomerDto(string Name, string Email);

public sealed record BookingDto(Guid Id, string ResourceId, CustomerDto Customer,
    DateTimeOffset Start, DateTimeOffset End, string Status, DateTimeOffset CreatedAt,
    DateTimeOffset? ConfirmedAt, DateTimeOffset? CancelledAt)
{
    public static BookingDto From(Booking booking) => new(booking.Id.Value, booking.ResourceId.Value,
        new CustomerDto(booking.Customer.Name, booking.Customer.Email.Value), booking.Range.Start,
        booking.Range.End, booking.Status.ToString(), booking.CreatedAt, booking.ConfirmedAt, booking.CancelledAt);
}

public sealed record BookingPage(IReadOnlyList<BookingDto> Items, int Page, int PageSize, int TotalCount);

public sealed record CreateBookingCommand(string? ResourceId, CustomerDto? Customer,
    DateTimeOffset? Start, DateTimeOffset? End) : IRequest<BookingDto>;

public sealed record ConfirmBookingCommand(Guid Id) : IRequest<BookingDto>;
public sealed record CancelBookingCommand(Guid Id, string? Reason) : IRequest<BookingDto>;
public sealed record GetBookingByIdQuery(Guid Id) : IRequest<BookingDto>;

public sealed record GetBookingsQuery(string? ResourceId, DateTimeOffset? From, DateTimeOffset? To,
    int Page = 1, int PageSize = 10, string Sort = "start") : IRequest<BookingPage>;

public sealed class BookingNotFoundException()
    : BookingException("booking.not_found", "No se encontró la reserva.");
