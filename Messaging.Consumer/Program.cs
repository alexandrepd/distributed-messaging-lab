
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

// Enable Publisher Confirms and confirmation tracking.
// Used by Retry and Dead Letter publications.

var channelOptions = new CreateChannelOptions(
    publisherConfirmationsEnabled: true,
    publisherConfirmationTrackingEnabled: true);

await using var channel =
    await connection.CreateChannelAsync(channelOptions);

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

const int maxAttempts = 3;
const int retryDelayMilliseconds = 5000;

// ======================================================
// DECLARE EXCHANGES
// ======================================================

await channel.ExchangeDeclareAsync(
    mainExchange, ExchangeType.Direct, durable: true);

await channel.ExchangeDeclareAsync(
    retryExchange, ExchangeType.Direct, durable: true);

await channel.ExchangeDeclareAsync(
    deadExchange, ExchangeType.Direct, durable: true);

// ======================================================
// DECLARE MAIN QUEUE
// ======================================================

await channel.QueueDeclareAsync(
    mainQueue,
    durable: true,
    exclusive: false,
    autoDelete: false);

// ======================================================
// DECLARE RETRY QUEUE
// ======================================================

var retryArguments = new Dictionary<string, object?>
{
    ["x-message-ttl"] = retryDelayMilliseconds,
    ["x-dead-letter-exchange"] = mainExchange,
    ["x-dead-letter-routing-key"] = mainRouteKey
};

await channel.QueueDeclareAsync(
    retryQueue,
    durable: true,
    exclusive: false,
    autoDelete: false,
    arguments: retryArguments);

// ======================================================
// DECLARE DEAD LETTER QUEUE
// ======================================================

await channel.QueueDeclareAsync(
    deadQueue,
    durable: true,
    exclusive: false,
    autoDelete: false);

// ======================================================
// CREATE BINDINGS
// ======================================================

await channel.QueueBindAsync(
    mainQueue, mainExchange, mainRouteKey);

await channel.QueueBindAsync(
    retryQueue, retryExchange, retryRouteKey);

await channel.QueueBindAsync(
    deadQueue, deadExchange, deadRouteKey);

// ======================================================
// CONSUMER CONFIGURATION
// ======================================================

// Process one message at a time.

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

    var originalMessageId =
        eventArgs.BasicProperties.MessageId;

    var retryCount = GetRetryCount(
        eventArgs.BasicProperties.Headers);

    var currentAttempt = retryCount + 1;

    var messageId = originalMessageId;

    try
    {
        // 1. Deserialize JSON.

        var order = JsonSerializer.Deserialize<OrderMessage>(body);

        if (order == null)
        {
            throw new InvalidOperationException(
                "Invalid order message.");
        }

        // 2. Validate MessageId.

        if (string.IsNullOrWhiteSpace(messageId))
        {
            throw new InvalidOperationException(
                "MessageId is missing.");
        }

        if (messageId != order.MessageId)
        {
            throw new InvalidOperationException(
                "MessageId mismatch.");
        }

        Console.WriteLine();
        Console.WriteLine(
            $"[Consumer] Received: Order #{order.OrderId}");

        Console.WriteLine(
            $"[Consumer] MessageId: {messageId}");

        Console.WriteLine(
            $"[Consumer] Attempt: {currentAttempt}/{maxAttempts}");

        // 3. Business processing.

        Console.WriteLine(
            $"[Consumer] Processing Order #{order.OrderId}");

        // Simulate processing failure for Order #5.

        if (order.OrderId == 5)
        {
            throw new InvalidOperationException(
                "Simulated processing error.");
        }

        // 4. Persist MessageId atomically.
        // The Producer already created the Order.

        var processed = await repository.ProcessOrderAsync(
            order,
            cancellationToken: eventArgs.CancellationToken);

        // 5. Handle duplicate messages.

        if (!processed)
        {
            Console.WriteLine(
                $"[Consumer] DUPLICATE detected: {messageId}");

            await channel.BasicAckAsync(
                deliveryTag: eventArgs.DeliveryTag,
                multiple: false);

            Console.WriteLine(
                $"[Consumer] ACK duplicate: {messageId}");

            return;
        }

        Console.WriteLine(
            $"[Consumer] SQL COMMIT: Order #{order.OrderId}");

        // 6. ACK only after SQL COMMIT.

        await channel.BasicAckAsync(
            deliveryTag: eventArgs.DeliveryTag,
            multiple: false);

        Console.WriteLine(
            $"[Consumer] ACK: Order #{order.OrderId}");
    }
    catch (Exception ex)
    {
        Console.WriteLine();
        Console.WriteLine(
            $"[Consumer] ERROR: {ex.Message}");

        // 7. Determine Retry or Dead Letter.

        var isRetry = currentAttempt < maxAttempts;

        var targetExchange = isRetry
            ? retryExchange
            : deadExchange;

        var targetRoutingKey = isRetry
            ? retryRouteKey
            : deadRouteKey;

        var nextRetryCount = isRetry
            ? currentAttempt
            : retryCount;

        // Preserve existing headers.

        var headers = eventArgs.BasicProperties.Headers == null
            ? new Dictionary<string, object?>()
            : new Dictionary<string, object?>(
                eventArgs.BasicProperties.Headers);

        headers["x-retry-count"] = nextRetryCount;

        // Generate an ID if the original message was invalid
        // and did not contain one.

        var outgoingMessageId =
            string.IsNullOrWhiteSpace(messageId)
                ? Guid.NewGuid().ToString("N")
                : messageId;

        var properties = new BasicProperties
        {
            MessageId = outgoingMessageId,
            ContentType = "application/json",
            Headers = headers
        };

        try
        {
            // 8. Publish Retry or Dead Letter.
            // Publisher Confirms are enabled.
            // mandatory = true detects unroutable messages.

            await channel.BasicPublishAsync(
                exchange: targetExchange,
                routingKey: targetRoutingKey,
                mandatory: true,
                basicProperties: properties,
                body: body);

            Console.WriteLine(
                $"[Consumer] Publication confirmed: {targetExchange}");

            // 9. ACK original only after confirmed publication.

            await channel.BasicAckAsync(
                deliveryTag: eventArgs.DeliveryTag,
                multiple: false);

            if (isRetry)
            {
                Console.WriteLine(
                    $"[Consumer] RETRY scheduled: {outgoingMessageId} " +
                    $"(next attempt: {currentAttempt + 1})");
            }
            else
            {
                Console.WriteLine(
                    $"[Consumer] DEAD LETTER: {outgoingMessageId}");
            }
        }
        catch (Exception publishException)
        {
            // Do not ACK the original message if publication fails.

            Console.WriteLine(
                $"[Consumer] RETRY/DLQ publication failed: " +
                publishException.Message);

            Console.WriteLine(
                "[Consumer] Original message will be requeued.");

            await channel.BasicNackAsync(
                deliveryTag: eventArgs.DeliveryTag,
                multiple: false,
                requeue: true);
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
Console.WriteLine(
    $"[Consumer] Listening on {mainQueue}");

Console.WriteLine(
    "[Consumer] Publisher Confirms enabled.");

Console.WriteLine(
    "[Consumer] Press ENTER to exit.");

Console.ReadLine();

// ======================================================
// HELPER METHODS
// ======================================================

static int GetRetryCount(
    IDictionary<string, object?>? headers)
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
