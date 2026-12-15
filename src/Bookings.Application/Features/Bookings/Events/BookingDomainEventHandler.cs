using Bookings.Application.Abstractions.Correlation;
using Bookings.Application.Abstractions.Messaging;
using Bookings.Application.Models.Messaging;
using Bookings.Domain.Events;
using Bookings.Domain.ValueObjects;

namespace Bookings.Application.Features.Bookings.Events;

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
