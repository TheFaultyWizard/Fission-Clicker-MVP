using System.Text.Json;
using System.Text.Json.Serialization;
using BreakInfinity;

namespace FissionClickerMVP.Services
{
    // lets upgrade json use plain numbers (50) or strings for huge ones ("1e300")
    public class BigDoubleJsonConverter : JsonConverter<BigDouble>
    {
        public override BigDouble Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Number)
            {
                double plainNumber = reader.GetDouble();
                return plainNumber;
            }

            if (reader.TokenType == JsonTokenType.String)
            {
                return BigDouble.Parse(reader.GetString()!);
            }

            throw new JsonException("expected a number or a numeric string for a bigdouble value");
        }

        public override void Write(Utf8JsonWriter writer, BigDouble value, JsonSerializerOptions options)
        {
            writer.WriteStringValue(value.ToString());
        }
    }
}
