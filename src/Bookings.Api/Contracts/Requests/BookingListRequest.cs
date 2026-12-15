using System.Globalization;
using Bookings.Api.Serialization;
using Bookings.Application.Features.Bookings.GetBookings;
using FluentValidation;
using FluentValidation.Results;

namespace Bookings.Api.Contracts.Requests;

public sealed class BookingListRequest
{
    public string? ResourceId { get; init; }
    public string? From { get; init; }
    public string? To { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 10;
    public string? Sort { get; init; }

    internal GetBookingsQuery ToQuery()
    {
        List<ValidationFailure> failures = [];
        var from = Parse(From, "from", failures);
        var to = Parse(To, "to", failures);
        if (failures.Count > 0)
            throw new ValidationException(failures);
        return new GetBookingsQuery(ResourceId, from, to, Page, PageSize, Sort ?? "start");
    }

    private static DateTimeOffset? Parse(string? value, string field, List<ValidationFailure> failures)
    {
        if (value is null)
            return null;
        if (OffsetDateJsonConverter.HasIsoOffset(value) &&
            DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return date;
        failures.Add(new ValidationFailure(field, OffsetDateJsonConverter.InvalidDate));
        return null;
    }
}
