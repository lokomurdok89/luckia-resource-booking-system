using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Bookings.Api.Serialization;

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
