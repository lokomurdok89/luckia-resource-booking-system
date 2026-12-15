using Bookings.Application.Models.Messaging;

namespace Bookings.Application.Abstractions.Messaging;

public interface IBookingEventOutbox
{
    void AddConfirmed(BookingIntegrationData data);
    void AddCancelled(BookingIntegrationData data, string? reason);
}
