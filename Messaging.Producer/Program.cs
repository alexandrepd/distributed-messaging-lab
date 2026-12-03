
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using System.Text.Json;

// ======================================================
// HOST CONFIGURATION
// ======================================================

// Monta o host genérico do .NET para carregar configurações.
var builder = Host.CreateApplicationBuilder(
    new HostApplicationBuilderSettings
    {
        Args = args,
        ContentRootPath = AppContext.BaseDirectory
    });

var configuration = builder.Configuration;

// ======================================================
// RABBITMQ CONNECTION
// ======================================================

var factory = new ConnectionFactory
{
    HostName = GetRequiredSetting(configuration, "RabbitMq:Host"),
    Port = int.Parse(GetRequiredSetting(configuration, "RabbitMq:Port")),
    UserName = GetRequiredSetting(configuration, "RabbitMq:UserName"),
    Password = GetRequiredSetting(configuration, "RabbitMq:Password")
};

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

// ======================================================
// EXCHANGE CONFIGURATION
// ======================================================

const string exchangeName = "orders.main.exchange";

await channel.ExchangeDeclareAsync(
    exchange: exchangeName,
    type: ExchangeType.Direct,
    durable: true
);

// ======================================================
// LAB 9 - RETRY PATTERN + DLQ
// ======================================================

// Identificador novo para não interferir nos testes
// anteriores de idempotência.

var messageId = "LAB9-ORDER-005-001";

var order = new
{
    MessageId = messageId,
    OrderId = 5,
    Amount = 500.00m,
    CreatedAt = DateTimeOffset.UtcNow
};

// Serialização JSON.
var body = JsonSerializer.SerializeToUtf8Bytes(order);

// Propriedades da mensagem RabbitMQ.
var properties = new BasicProperties
{
    MessageId = messageId,
    ContentType = "application/json"
};

// ======================================================
// PUBLISH MESSAGE
// ======================================================

await channel.BasicPublishAsync(
    exchange: exchangeName,
    routingKey: "orders.process",
    mandatory: false,
    basicProperties: properties,
    body: body
);

Console.WriteLine(
    $"[Producer] Published: {messageId} | Order: {order.OrderId}");

// ======================================================
// CONFIGURATION HELPER
// ======================================================

static string GetRequiredSetting(
    IConfiguration configuration,
    string key)
{
    var value = configuration[key];

    if (string.IsNullOrWhiteSpace(value))
    {
        throw new InvalidOperationException(
            $"Required configuration '{key}' is missing.");
    }

    if (value == "__SET_WITH_USER_SECRETS__")
    {
        throw new InvalidOperationException(
            $"Configuration '{key}' is still a placeholder; " +
            "set it with dotnet user-secrets.");
    }

    return value;
}
