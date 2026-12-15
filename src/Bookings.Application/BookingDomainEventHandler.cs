using Bookings.Domain;

namespace Bookings.Application;

public sealed class BookingDomainEventHandler(IBookingEventOutbox outbox, ICorrelationContext correlation)
{
    public void Handle(BookingEvent domainEvent)
    {
        switch (domainEvent)
        {
            case BookingConfirmed confirmed:
                outbox.AddConfirmed(Map(confirmed, confirmed.ResourceId, confirmed.Range, confirmed.CustomerEmail));
                break;
            case BookingCancelled cancelled:
                outbox.AddCancelled(Map(cancelled, cancelled.ResourceId, cancelled.Range, cancelled.CustomerEmail),
                    cancelled.Reason);
                break;
            // BookingCreated is a domain fact, without a public integration event in V1.
        }
    }

    private BookingIntegrationData Map(BookingEvent domainEvent, ResourceId resourceId, DateRange range, Email email) =>
        new(domainEvent.EventId, domainEvent.OccurredAtUtc, correlation.CorrelationId,
            domainEvent.BookingId.Value, resourceId.Value, range.Start, range.End, email.Value);
}
