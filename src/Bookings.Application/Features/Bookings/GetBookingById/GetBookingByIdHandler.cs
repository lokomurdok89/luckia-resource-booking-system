using Bookings.Application.Abstractions.Persistence;
using Bookings.Application.Exceptions;
using Bookings.Application.Models.Bookings;
using Bookings.Domain.ValueObjects;
using MediatR;

namespace Bookings.Application.Features.Bookings.GetBookingById;

internal sealed class GetBookingByIdHandler(IBookingReadStore store)
    : IRequestHandler<GetBookingByIdQuery, BookingDto>
{
    public async Task<BookingDto> Handle(GetBookingByIdQuery request, CancellationToken ct) =>
        await store.GetAsync(new BookingId(request.Id), ct) ?? throw new BookingNotFoundException();
}
