
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System.Text;
using System.Text.Json;
using Messaging.Consumer.Data;
using Messaging.Consumer.Models;

// ======================================================
// HOST CONFIGURATION
// ======================================================

var builder = Host.CreateApplicationBuilder(
    new HostApplicationBuilderSettings
    {
        Args = args,
        ContentRootPath = AppContext.BaseDirectory
    });

var configuration = builder.Configuration;

// ======================================================
// SQL SERVER CONFIGURATION
// ======================================================

var connectionString = GetRequiredSetting(
    configuration,
    "ConnectionStrings:RabbitMQLab");

var repository = new SqlMessageRepository(connectionString);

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

// Declare Exchanges

await channel.ExchangeDeclareAsync(
    mainExchange, ExchangeType.Direct, durable: true);

await channel.ExchangeDeclareAsync(
    retryExchange, ExchangeType.Direct, durable: true);

await channel.ExchangeDeclareAsync(
    deadExchange, ExchangeType.Direct, durable: true);

// Declare Main Queue

await channel.QueueDeclareAsync(
    mainQueue,
    durable: true,
    exclusive: false,
    autoDelete: false);

// Declare Retry Queue

var retryArguments = new Dictionary<string, object?>
{
    ["x-message-ttl"] = 5000,
    ["x-dead-letter-exchange"] = mainExchange,
    ["x-dead-letter-routing-key"] = mainRouteKey
};

await channel.QueueDeclareAsync(
    retryQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: retryArguments);

// Declare Dead Letter Queue

await channel.QueueDeclareAsync(
    deadQueue,
    durable: true,
    exclusive: false,
    autoDelete: false);

// Create Bindings

await channel.QueueBindAsync(
    mainQueue, mainExchange, mainRouteKey);

await channel.QueueBindAsync(
    retryQueue, retryExchange, retryRouteKey);

await channel.QueueBindAsync(
    deadQueue, deadExchange, deadRouteKey);

// ======================================================
// CONSUMER CONFIGURATION
// ======================================================

const int maxAttempts = 3;

// Process one unacknowledged message at a time.

await channel.BasicQosAsync(
    prefetchSize: 0,
    prefetchCount: 1,
    global: false);

var consumer = new AsyncEventingBasicConsumer(channel);

// ======================================================
// MESSAGE PROCESSING
// ======================================================

consumer.ReceivedAsync += async (sender, eventArgs) =>
{
    var body = eventArgs.Body.ToArray();

    // 1. Deserialize JSON.

    var order = JsonSerializer.Deserialize<OrderMessage>(body);

    if (order == null)
    {
        throw new InvalidOperationException("Invalid order message");
    }

    // 2. Read and validate MessageId.

    var messageId = eventArgs.BasicProperties.MessageId;

    if (string.IsNullOrWhiteSpace(messageId) ||
        messageId != order.MessageId)
    {
        throw new InvalidOperationException("Invalid MessageId");
    }

    Console.WriteLine();
    Console.WriteLine($"[Consumer] Received: Order #{order.OrderId}");
    Console.WriteLine($"[Consumer] MessageId: {messageId}");

    // 3. Read retry counter.

    var retryCount = GetRetryCount(
        eventArgs.BasicProperties.Headers);

    var currentAttempt = retryCount + 1;

    Console.WriteLine(
        $"[Consumer] Attempt: {currentAttempt}/{maxAttempts}");

    try
    {
        // 4. Business processing.

        Console.WriteLine(
            $"[Consumer] Processing Order #{order.OrderId}");

        // Simulate processing failure for Order #5.
        // This must happen BEFORE SQL persistence.

        if (order.OrderId == 5)
        {
            throw new Exception("Simulated processing error");
        }

        // 5. Persist order and register MessageId atomically.

        var processed = await repository.ProcessOrderAsync(
            order,
            cancellationToken: eventArgs.CancellationToken);

        // 6. Handle duplicate messages.

        if (!processed)
        {
            Console.WriteLine(
                $"[Consumer] DUPLICATE detected: {messageId}");

            await channel.BasicAckAsync(
                deliveryTag: eventArgs.DeliveryTag,
                multiple: false);

            return;
        }

        Console.WriteLine(
            $"[Consumer] SQL COMMIT: Order #{order.OrderId}");

        // 7. ACK original message.

        await channel.BasicAckAsync(
            deliveryTag: eventArgs.DeliveryTag,
            multiple: false);

        Console.WriteLine(
            $"[Consumer] ACK: Order #{order.OrderId}");
    }
    catch (Exception ex)
    {
        Console.WriteLine(
            $"[Consumer] ERROR: {ex.Message}");

        if (currentAttempt < maxAttempts)
        {
            // 8. Prepare next retry.

            var newRetryCount = retryCount + 1;

            var properties = new BasicProperties
            {
                MessageId = messageId,
                ContentType = "application/json",
                Headers = new Dictionary<string, object?>
                {
                    ["x-retry-count"] = newRetryCount
                }
            };

            // 9. Publish to Retry Exchange.

            await channel.BasicPublishAsync(
                exchange: retryExchange,
                routingKey: retryRouteKey,
                mandatory: false,
                basicProperties: properties,
                body: body);

            // 10. ACK original message after publishing.

            await channel.BasicAckAsync(
                deliveryTag: eventArgs.DeliveryTag,
                multiple: false);

            Console.WriteLine(
                $"[Consumer] RETRY scheduled: Order #{order.OrderId} " +
                $"(next attempt: {newRetryCount + 1})");
        }
        else
        {
            // 11. Maximum attempts reached.

            var properties = new BasicProperties
            {
                MessageId = messageId,
                ContentType = "application/json",
                Headers = new Dictionary<string, object?>
                {
                    ["x-retry-count"] = retryCount
                }
            };

            // 12. Publish to Dead Letter Exchange.

            await channel.BasicPublishAsync(
                exchange: deadExchange,
                routingKey: deadRouteKey,
                mandatory: false,
                basicProperties: properties,
                body: body);

            // 13. ACK original message.

            await channel.BasicAckAsync(
                deliveryTag: eventArgs.DeliveryTag,
                multiple: false);

            Console.WriteLine(
                $"[Consumer] DEAD LETTER: Order #{order.OrderId}");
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
