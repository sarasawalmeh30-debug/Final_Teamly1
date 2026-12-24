using System.Text.Json;
using System.Text.Json.Serialization;

namespace TEAMLY.Web.Services;

// SQL Server drops DateTime.Kind. Every stored instant is UTC, so API responses must say so;
// otherwise browsers read the value as local time and show it three hours early in Amman.
public sealed class UtcDateTimeConverter : JsonConverter<DateTime>
{
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetDateTime();

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(value, DateTimeKind.Utc) : value);
}
