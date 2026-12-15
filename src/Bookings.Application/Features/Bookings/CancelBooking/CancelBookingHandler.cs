using Bookings.Application.Abstractions.Persistence;
using Bookings.Application.Exceptions;
using Bookings.Application.Models.Bookings;
using Bookings.Domain.ValueObjects;
using MediatR;

namespace Bookings.Application.Features.Bookings.CancelBooking;

internal sealed class CancelBookingHandler(IBookingRepository repository, IUnitOfWork unitOfWork, TimeProvider clock)
    : IRequestHandler<CancelBookingCommand, BookingDto>
{
    public async Task<BookingDto> Handle(CancelBookingCommand request, CancellationToken ct)
    {
        var booking = await repository.GetByIdAsync(new BookingId(request.Id), ct)
            ?? throw new BookingNotFoundException();

        booking.Cancel(request.Reason, clock);
        await unitOfWork.SaveChangesAsync(ct);
        return BookingDto.From(booking);
    }
}
