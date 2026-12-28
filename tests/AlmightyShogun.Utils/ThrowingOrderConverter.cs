using System.Text.Json;
using System.Text.Json.Serialization;

namespace AlmightyShogun.Utils.Tests;

public sealed class ThrowingOrderConverter : JsonConverter<Order>
{
    public override Order Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => throw new InvalidOperationException("The converter refuses every order.");

    public override void Write(Utf8JsonWriter writer, Order value, JsonSerializerOptions options)
        => throw new InvalidOperationException("The converter refuses every order.");
}
