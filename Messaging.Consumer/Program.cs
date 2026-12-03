using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System.Text;
using System.Threading.Tasks;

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

await using var connection = await factory.CreateConnectionAsync();
await using var channel = await connection.CreateChannelAsync();

// ======================================================
// RABBITMQ TOPOLOGY
// ======================================================
const string mainExchange = "orders.main.exchange";
const string retryExchange = "orders.retry.exchange";
const string deadExchange = "orders.dlx";

const string mainQueue = "orders.work.dlx";
const string retryQueue = "orders.retry";
const string deadQueue = "orders.dead";

const string mainRouteKey = "orders.process";
const string retryRouteKey = "orders.retry";
const string deadRouteKey = "orders.dead";

//declarea exchanges

await channel.ExchangeDeclareAsync(mainExchange, ExchangeType.Direct, durable: true);
await channel.ExchangeDeclareAsync(retryExchange, ExchangeType.Direct, durable: true);
await channel.ExchangeDeclareAsync(deadExchange, ExchangeType.Direct, durable: true);

// Declare Main Queue
await channel.QueueDeclareAsync(mainQueue, durable: true, exclusive: false, autoDelete: false);

// Declare Retry Queue
var retryArguments = new Dictionary<string, object?>
{
    ["x-message-ttl"] = 5000,
    ["x-dead-letter-exchange"] = mainExchange,
    ["x-dead-letter-routing-key"] = mainRouteKey
};
await channel.QueueDeclareAsync(retryQueue, durable: true, exclusive: false, autoDelete: false, arguments: retryArguments);

// Declare Dead Letter Queue
await channel.QueueDeclareAsync(deadQueue, durable: true, exclusive: false, autoDelete: false);

// Create Bindings
await channel.QueueBindAsync(mainQueue, mainExchange, mainRouteKey);
await channel.QueueBindAsync(retryQueue, retryExchange, retryRouteKey);
await channel.QueueBindAsync(deadQueue, deadExchange, deadRouteKey);

// ======================================================
// CONSUMER CONFIGURATION
// ======================================================

const int maxAttempts = 3;

// Process one unacknowledged message at a time.

await channel.BasicQosAsync(
prefetchSize: 0,
prefetchCount: 1,
global: false
);

var consumer = new AsyncEventingBasicConsumer(channel);

consumer.ReceivedAsync += async (sender, eventArgs) =>
{
    var body = eventArgs.Body.ToArray(); // payload chega como bytes
    var message = Encoding.UTF8.GetString(body);

    // Read retry counter from message headers.

    var retryCount = GetRetryCount(eventArgs.BasicProperties.Headers);

    var currentAttempt = retryCount + 1;

    Console.WriteLine();
    Console.WriteLine($"[Consumer] Received: {message}");
    Console.WriteLine($"[Consumer] Attempt: {currentAttempt}/{maxAttempts}");

    try
    {
        // Simulate business processing.

        Console.WriteLine($"[Consumer] Processing: {message}");

        await Task.Delay(1000);

        // Simulate an error for Order #5.

        if (message.Contains("Order: #5"))
        {
            throw new Exception("Simulated processing error");
        }

        await channel.BasicAckAsync(
            deliveryTag: eventArgs.DeliveryTag,
            multiple: false);

        Console.WriteLine($"[Consumer] ACK: {message}");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[Consumer] ERROR: {ex.Message}");

        if (currentAttempt < maxAttempts)
        {
            // Schedule another attempt.

            var newRetryCount = retryCount + 1;

            var properties = new BasicProperties
            {
                Headers = new Dictionary<string, object?>
                {
                    ["x-retry-count"] = newRetryCount
                }
            };

            // publish to Rerty Exchange
            await channel.BasicPublishAsync(
                exchange: retryExchange,
                routingKey: retryRouteKey,
                mandatory: false,
                basicProperties: properties,
                body: eventArgs.Body
            );

            // ACK original message only after publishing.

            await channel.BasicNackAsync(
                deliveryTag: eventArgs.DeliveryTag,
                multiple: false,
                requeue: false);

            Console.WriteLine(
                    $"[Consumer] RETRY scheduled: {message} " +
                    $"(next attempt: {newRetryCount + 1})");
        }
        else
        {
            // Maximum attempts reached.
            // Send message to Dead Letter Exchange.

            var properties = new BasicProperties
            {
                Headers = new Dictionary<string, object?>
                {
                    ["x-retry-count"] = retryCount
                }
            };

            await channel.BasicPublishAsync(
                exchange: deadExchange,
                routingKey: deadRouteKey,
                mandatory: false,
                basicProperties: properties,
                body: eventArgs.Body
            );

            await channel.BasicAckAsync(
                deliveryTag: eventArgs.DeliveryTag,
                multiple: false);
            
            Console.WriteLine(
                $"[Consumer] DEAD LETTER: {message}");
        }
    }
};

// ======================================================
// START CONSUMING
// ======================================================

await channel.BasicConsumeAsync(
    queue: mainQueue,
    autoAck: false,
    consumer: consumer);

Console.WriteLine();
Console.WriteLine($"[Consumer] Listening on {mainQueue}");
Console.WriteLine("[Consumer] Press ENTER to exit.");

Console.ReadLine();

// ======================================================
// HELPER METHODS
// ======================================================

static int GetRetryCount(IDictionary<string, object?>? headers)
{
    if (headers == null ||
        !headers.TryGetValue("x-retry-count", out var value))
    {
        return 0;
    }

    return value switch
    {
        int number => number,
        long number => checked((int)number),
        byte[] bytes => int.Parse(
            Encoding.UTF8.GetString(bytes)),
        _ => Convert.ToInt32(value)
    };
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