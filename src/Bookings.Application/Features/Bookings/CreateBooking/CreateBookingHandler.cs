using Bookings.Application.Abstractions.Persistence;
using Bookings.Application.Models.Bookings;
using Bookings.Domain;
using Bookings.Domain.ValueObjects;
using MediatR;

namespace Bookings.Application.Features.Bookings.CreateBooking;

internal sealed class CreateBookingHandler(IBookingRepository repository, IUnitOfWork unitOfWork, TimeProvider clock)
    : IRequestHandler<CreateBookingCommand, BookingDto>
{
    public async Task<BookingDto> Handle(CreateBookingCommand request, CancellationToken ct)
    {
        var booking = Booking.Create(new BookingId(Guid.NewGuid()), new ResourceId(request.ResourceId!),
            new Customer(request.Customer!.Name, new Email(request.Customer.Email)),
            new DateRange(request.Start!.Value, request.End!.Value), clock);

        await repository.AddAsync(booking, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return BookingDto.From(booking);
    }
}
