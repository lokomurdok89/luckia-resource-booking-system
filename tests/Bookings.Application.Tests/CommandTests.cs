using Bookings.Domain;
using FluentValidation;
using Xunit;

namespace Bookings.Application.Tests;

public sealed class CommandTests
{
    private static readonly DateTimeOffset Now = new(2035, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly TimeProvider Clock = new FixedClock();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Confirm_checks_spec_and_commits_only_on_success(bool overlap)
    {
        var repo = new Store(overlap);
        var handler = new ConfirmBookingHandler(repo, repo, Clock);
        var command = new ConfirmBookingCommand(repo.Booking.Id.Value);
        if (overlap)
        {
            await Assert.ThrowsAsync<BookingOverlapException>(() => handler.Handle(command, default));
            Assert.Equal(0, repo.Commits);
            Assert.Equal(BookingStatus.Pending, repo.Booking.Status);
            Assert.Single(repo.Booking.DomainEvents);
        }
        else
        {
            var result = await handler.Handle(command, default);
            Assert.Equal("Confirmed", result.Status);
            Assert.Equal(1, repo.Commits);
        }

        Assert.Equal(new ConfirmedOverlappingBookingSpec(repo.Booking.ResourceId, repo.Booking.Range, repo.Booking.Id),
            repo.LastSpec);
    }

    [Fact]
    public async Task Confirm_does_not_query_overlap_if_transition_is_invalid()
    {
        var repo = new Store(true);
        repo.Booking.Cancel(null, Clock);
        var handler = new ConfirmBookingHandler(repo, repo, Clock);
        await Assert.ThrowsAsync<InvalidTransitionException>(() =>
            handler.Handle(new ConfirmBookingCommand(repo.Booking.Id.Value), default));
        Assert.Null(repo.LastSpec);
        Assert.Equal(0, repo.Commits);
    }

    [Fact]
    public async Task Validation_behavior_blocks_next_and_reports_fields()
    {
        var behavior = new ValidationBehavior<CreateBookingCommand, BookingDto>([new CreateBookingValidator(Clock)]);
        var request = new CreateBookingCommand(" ", new CustomerDto(" ", "invalid"), Now, Now);
        var error = await Assert.ThrowsAsync<ValidationException>(() => behavior.Handle(request,
            _ => throw new InvalidOperationException("Handler should not run"), default));

        Assert.Equal(new[] { "customer.email", "customer.name", "end", "resourceId", "start" },
            error.Errors.Select(x => x.PropertyName).Order());
    }

    [Fact]
    public async Task Validation_behavior_passes_valid_request_to_next()
    {
        var behavior = new ValidationBehavior<CreateBookingCommand, BookingDto>([new CreateBookingValidator(Clock)]);
        var booking = new Store(false).Booking;
        var expected = BookingDto.From(booking);
        var request = new CreateBookingCommand(expected.ResourceId, expected.Customer, expected.Start, expected.End);
        Assert.Same(expected, await behavior.Handle(request, _ => Task.FromResult(expected), default));
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Store(bool overlap) : IBookingRepository, IUnitOfWork
    {
        public Booking Booking { get; } = Booking.Create(new BookingId(Guid.NewGuid()), new ResourceId("Room-A"),
            new Customer("Demo", new Email("demo@example.org")), new DateRange(Now.AddHours(10), Now.AddHours(11)), Clock);
        public ConfirmedOverlappingBookingSpec? LastSpec { get; private set; }
        public int Commits { get; private set; }

        public Task<Booking?> GetByIdAsync(BookingId id, CancellationToken ct) =>
            Task.FromResult(id == Booking.Id ? Booking : null);

        public Task AddAsync(Booking booking, CancellationToken ct) => throw new NotSupportedException();

        public Task<bool> AnyAsync(ConfirmedOverlappingBookingSpec spec, CancellationToken ct)
        {
            LastSpec = spec;
            return Task.FromResult(overlap);
        }

        public Task SaveChangesAsync(CancellationToken ct)
        {
            Commits++;
            return Task.CompletedTask;
        }
    }
}
