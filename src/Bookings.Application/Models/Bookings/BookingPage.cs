namespace Bookings.Application.Models.Bookings;

public sealed record BookingPage(IReadOnlyList<BookingDto> Items, int Page, int PageSize, int TotalCount);
