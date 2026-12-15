using Bookings.Application.Abstractions.Persistence;
using Bookings.Application.Exceptions;
using Bookings.Application.Models.Bookings;
using Bookings.Domain.Specifications;
using Bookings.Domain.ValueObjects;
using MediatR;

namespace Bookings.Application.Features.Bookings.ConfirmBooking;

public sealed class ConfirmBookingHandler(IBookingRepository repository, IUnitOfWork unitOfWork, TimeProvider clock)
    : IRequestHandler<ConfirmBookingCommand, BookingDto>
{
    public async Task<BookingDto> Handle(ConfirmBookingCommand request, CancellationToken ct)
    {
        var booking = await repository.GetByIdAsync(new BookingId(request.Id), ct)
            ?? throw new BookingNotFoundException();

        booking.EnsureCanConfirm();
        var overlap = await repository.AnyAsync(
            new ConfirmedOverlappingBookingSpec(booking.ResourceId, booking.Range, booking.Id), ct);
        booking.Confirm(overlap, clock);
        await unitOfWork.SaveChangesAsync(ct);
        return BookingDto.From(booking);
    }
}
