using System.Text;
using System.Text.Json;

namespace AlmightyShogun.Utils.Tests;

public sealed class DeserializeExtensionsTests
{
    private static readonly JsonSerializerOptions _snakeCase = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    [Theory]
    [InlineData("""{"orderId":7,"customerName":"Ann"}""")]
    [InlineData("""{"OrderId":7,"CustomerName":"Ann"}""")]
    [InlineData("""{"ORDERID":"7","customername":"Ann"}""")]
    public void TryDeserialize_WhenTheJsonIsValid_ReturnsTheValueWithTheWebDefaults(string json)
    {
        bool deserialized = json.TryDeserialize(out Order? order);

        Assert.True(deserialized, $"Not deserialized: {json}");
        Assert.Equal(new Order(7, "Ann"), order);
    }

    [Fact]
    public void TryDeserialize_WhenGivenOptions_UsesThem()
    {
        bool deserialized = """{"order_id":7,"customer_name":"Ann"}""".TryDeserialize(out Order? order, _snakeCase);

        Assert.True(deserialized);
        Assert.Equal(new Order(7, "Ann"), order);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("[7]")]
    [InlineData("not json")]
    [InlineData("""{"orderId":"seven"}""")]
    public void TryDeserialize_WhenTheJsonIsMalformed_ReturnsFalse(string json)
    {
        bool deserialized = json.TryDeserialize(out Order? order);

        Assert.False(deserialized, $"Deserialized: {json}");
        Assert.Null(order);
    }

    [Fact]
    public void TryDeserialize_WhenTheJsonIsNull_ReturnsFalse()
    {
        bool deserialized = "null".TryDeserialize(out Order? order);

        Assert.False(deserialized);
        Assert.Null(order);
    }

    [Fact]
    public void TryDeserialize_WhenTheTypeIsNotSupported_ReturnsFalse()
    {
        bool deserialized = "{}".TryDeserialize(out IGreeter? greeter);

        Assert.False(deserialized);
        Assert.Null(greeter);
    }

    [Fact]
    public void TryDeserialize_WhenTheStringIsNull_ThrowsArgumentNullException()
    {
        string json = null!;

        Assert.Throws<ArgumentNullException>(() => json.TryDeserialize(out Order? _));
    }

    [Fact]
    public void TryDeserialize_WhenAnotherExceptionIsThrown_LetsItThrough()
    {
        JsonSerializerOptions options = new() { Converters = { new ThrowingOrderConverter() } };

        Assert.Throws<InvalidOperationException>(() => """{"orderId":7}""".TryDeserialize(out Order? _, options));
    }

    [Theory]
    [InlineData("""{"orderId":7,"customerName":"Ann"}""")]
    [InlineData("""{"OrderId":7,"CustomerName":"Ann"}""")]
    [InlineData("""{"ORDERID":"7","customername":"Ann"}""")]
    public async Task DeserializeAsync_WhenTheJsonIsValid_ReturnsTheValueWithTheWebDefaults(string json)
    {
        using MemoryStream stream = JsonStream(json);

        Order? order = await stream.DeserializeAsync<Order>(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(new Order(7, "Ann"), order);
    }

    [Fact]
    public async Task DeserializeAsync_WhenGivenOptions_UsesThem()
    {
        using MemoryStream stream = JsonStream("""{"order_id":7,"customer_name":"Ann"}""");

        Order? order = await stream.DeserializeAsync<Order>(_snakeCase, TestContext.Current.CancellationToken);

        Assert.Equal(new Order(7, "Ann"), order);
    }

    [Fact]
    public async Task DeserializeAsync_WhenTheJsonIsNull_ReturnsNull()
    {
        using MemoryStream stream = JsonStream("null");

        Assert.Null(await stream.DeserializeAsync<Order>(cancellationToken: TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("not json")]
    public async Task DeserializeAsync_WhenTheJsonIsMalformed_ThrowsJsonException(string json)
    {
        using MemoryStream stream = JsonStream(json);

        await Assert.ThrowsAsync<JsonException>(
            async () => await stream.DeserializeAsync<Order>(cancellationToken: TestContext.Current.CancellationToken)
        );
    }

    [Fact]
    public async Task DeserializeAsync_WhenTheTypeIsNotSupported_ThrowsNotSupportedException()
    {
        using MemoryStream stream = JsonStream("{}");

        await Assert.ThrowsAsync<NotSupportedException>(
            async () => await stream.DeserializeAsync<IGreeter>(cancellationToken: TestContext.Current.CancellationToken)
        );
    }

    [Fact]
    public async Task DeserializeAsync_WhenCanceled_ThrowsOperationCanceledException()
    {
        using MemoryStream stream = JsonStream("""{"orderId":7,"customerName":"Ann"}""");

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await stream.DeserializeAsync<Order>(cancellationToken: new CancellationToken(true))
        );
    }

    [Fact]
    public async Task DeserializeAsync_WhenTheStreamIsPartlyRead_ReadsFromTheCurrentPositionAndLeavesItOpen()
    {
        using MemoryStream stream = JsonStream("""garbage{"orderId":7,"customerName":"Ann"}""");

        stream.Position = "garbage".Length;

        Order? order = await stream.DeserializeAsync<Order>(cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(new Order(7, "Ann"), order);
        Assert.True(stream.CanRead, "The stream was disposed.");
    }

    private static MemoryStream JsonStream(string json) => new(Encoding.UTF8.GetBytes(json));
}
