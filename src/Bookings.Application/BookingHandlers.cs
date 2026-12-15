using Bookings.Domain;
using MediatR;

namespace Bookings.Application;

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

internal sealed class GetBookingByIdHandler(IBookingReadStore store)
    : IRequestHandler<GetBookingByIdQuery, BookingDto>
{
    public async Task<BookingDto> Handle(GetBookingByIdQuery request, CancellationToken ct) =>
        await store.GetAsync(new BookingId(request.Id), ct) ?? throw new BookingNotFoundException();
}

internal sealed class GetBookingsHandler(IBookingReadStore store) : IRequestHandler<GetBookingsQuery, BookingPage>
{
    public Task<BookingPage> Handle(GetBookingsQuery request, CancellationToken ct) => store.ListAsync(request, ct);
}
