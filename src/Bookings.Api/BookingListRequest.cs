using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Bookings.Application;
using FluentValidation;
using FluentValidation.Results;

namespace Bookings.Api;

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

internal sealed partial class OffsetDateJsonConverter : JsonConverter<DateTimeOffset>
{
    internal const string InvalidDate = "Usa una fecha ISO 8601 con zona horaria (Z u offset).";

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}(?::\d{2}(?:\.\d{1,7})?)?(?:Z|[+-]\d{2}:\d{2})\z",
        RegexOptions.CultureInvariant)]
    private static partial Regex IsoOffsetPattern();

    internal static bool HasIsoOffset(string value) => IsoOffsetPattern().IsMatch(value);

    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String && reader.GetString() is { } date
            && HasIsoOffset(date) && reader.TryGetDateTimeOffset(out var result))
            return result;
        throw new JsonException(InvalidDate);
    }

    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value);
}
