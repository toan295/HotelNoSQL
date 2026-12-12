using System.Text.Json;
using System.Text.Json.Serialization;

namespace HotelNoSQL.Api.Middlewares;

public class VndMoneyJsonConverter : JsonConverter<decimal>
{
    public override decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => SoNguyen(reader.GetDecimal());

    internal static decimal SoNguyen(decimal v)
        => v == decimal.Truncate(v) ? v : throw new JsonException("Số tiền VNĐ phải là số nguyên (không có phần lẻ).");

    public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options)
        => writer.WriteNumberValue(Math.Round(value, 0, MidpointRounding.AwayFromZero));
}

public class NullableVndMoneyJsonConverter : JsonConverter<decimal?>
{
    public override decimal? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => reader.TokenType == JsonTokenType.Null ? null : VndMoneyJsonConverter.SoNguyen(reader.GetDecimal());

    public override void Write(Utf8JsonWriter writer, decimal? value, JsonSerializerOptions options)
    {
        if (value is null) writer.WriteNullValue();
        else writer.WriteNumberValue(Math.Round(value.Value, 0, MidpointRounding.AwayFromZero));
    }
}
