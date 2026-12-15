using Bookings.Application.Behaviors;
using Bookings.Application.Features.Bookings.CreateBooking;
using Bookings.Application.Models.Bookings;
using Bookings.Application.Tests.Doubles;
using FluentValidation;
using Xunit;

namespace Bookings.Application.Tests.Behaviors;

public sealed class ValidationBehaviorTests
{
    private static readonly TimeProvider Clock = new FixedClock();

    [Fact]
    public async Task Validation_behavior_blocks_next_and_reports_fields()
    {
        var behavior = new ValidationBehavior<CreateBookingCommand, BookingDto>([new CreateBookingValidator(Clock)]);
        var request = new CreateBookingCommand(" ", new CustomerDto(" ", "invalid"), FixedClock.Now, FixedClock.Now);
        var error = await Assert.ThrowsAsync<ValidationException>(() => behavior.Handle(request,
            _ => throw new InvalidOperationException("Handler should not run"), default));

        Assert.Equal(new[] { "customer.email", "customer.name", "end", "resourceId", "start" },
            error.Errors.Select(x => x.PropertyName).Order());
    }

    [Fact]
    public async Task Validation_behavior_passes_valid_request_to_next()
    {
        var behavior = new ValidationBehavior<CreateBookingCommand, BookingDto>([new CreateBookingValidator(Clock)]);
        var booking = new BookingStoreDouble(false).Booking;
        var expected = BookingDto.From(booking);
        var request = new CreateBookingCommand(expected.ResourceId, expected.Customer, expected.Start, expected.End);
        Assert.Same(expected, await behavior.Handle(request, _ => Task.FromResult(expected), default));
    }
}
