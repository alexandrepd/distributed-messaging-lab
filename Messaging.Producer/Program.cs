using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using System.Text.Json;

// Monta o host genérico do .NET só para carregar a configuração
// (appsettings.json, appsettings.Development.json, user-secrets, variáveis de ambiente).
var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});
var configuration = builder.Configuration;

// Fábrica de conexões: aponta para o broker RabbitMQ usando os valores da configuração.
var factory = new ConnectionFactory
{
    HostName = GetRequiredSetting(configuration, "RabbitMq:Host"),
    Port = int.Parse(GetRequiredSetting(configuration, "RabbitMq:Port")),
    UserName = GetRequiredSetting(configuration, "RabbitMq:UserName"),
    Password = GetRequiredSetting(configuration, "RabbitMq:Password")
};

// Conexão = socket TCP com o broker; Channel = "canal lógico" dentro da conexão,
// por onde passam os comandos AMQP (declarar fila, publicar, etc.).
await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

const string exchangeName = "orders.main.exchange";

// Work queue: aqui NÃO há exchange customizado. A fila é declarada diretamente
// e as mensagens são publicadas no exchange DEFAULT (""), um direct exchange
// implícito que roteia para a fila cujo nome é igual à routing key.
// A declaração é idempotente: se a fila já existir com os mesmos parâmetros, não faz nada.
await channel.ExchangeDeclareAsync(
    exchange: exchangeName,
    type: ExchangeType.Direct,
    durable: true
);

// for (var i = 1; i <= 20; i++)
// {
//     var messageId = Guid.NewGuid().ToString();

//     var order = new
//     {
//         MessageId = messageId,
//         OrderId = i,
//         Amount = 250.00m,
//         CreatedAt = DateTimeOffset.UtcNow
//     };

//     var body = JsonSerializer.SerializeToUtf8Bytes(order);

//     var properties = new BasicProperties
//     {
//         MessageId = messageId,
//         ContentType = "application/json"
//     };

//     await channel.BasicPublishAsync(
//         exchange: exchangeName,
//         routingKey: "orders.process",
//         mandatory: false,
//         basicProperties: properties,
//         body: body
//     );

//     Console.WriteLine(
//         $"[Producer] Published: {messageId} | Order: {i}");
// }

// LAB 8 - TESTE DE MENSAGEM DUPLICADA

var messageId = "LAB8-DUPLICATE-001";

var order = new
{
    MessageId = messageId,
    OrderId = 1001,
    Amount = 250.00m,
    CreatedAt = DateTimeOffset.UtcNow
};

var body = JsonSerializer.SerializeToUtf8Bytes(order);

var properties = new BasicProperties
{
    MessageId = messageId,
    ContentType = "application/json"
};

// Publicar a mesma mensagem duas vezes.

for (var i = 1; i <= 2; i++)
{
    await channel.BasicPublishAsync(
        exchange: exchangeName,
        routingKey: "orders.process",
        mandatory: false,
        basicProperties: properties,
        body: body);

    Console.WriteLine(
        $"[Producer] Published copy {i}: {messageId}");
}

static string GetRequiredSetting(IConfiguration configuration, string key)
{
    var value = configuration[key];
    if (string.IsNullOrWhiteSpace(value))
    {
        throw new InvalidOperationException($"Required configuration '{key}' is missing.");
    }

    if (value == "__SET_WITH_USER_SECRETS__")
    {
        throw new InvalidOperationException($"Configuration '{key}' is still a placeholder; set it with dotnet user-secrets.");
    }
    return value;
}