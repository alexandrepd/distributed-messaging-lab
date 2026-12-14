using Messaging.OutboxPublisher.Data;
using Messaging.OutboxPublisher.Models;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using System.Text;

namespace Messaging.OutboxPublisher.Services;

public sealed class OutboxBackgroundService : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan PublishTimeout = TimeSpan.FromSeconds(30);
    private readonly OutboxRepository _repository;
    private readonly ILogger<OutboxBackgroundService> _logger;
    private readonly ConnectionFactory _factory;

    public OutboxBackgroundService(
        OutboxRepository repository,
        ConnectionFactory factory,
        ILogger<OutboxBackgroundService> logger)
    {
        _repository = repository;
        _factory = factory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Outbox Publisher started.");

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                string? activeMessageId = null;
                try
                {
                    await using var connection = await _factory.CreateConnectionAsync(stoppingToken);
                    await using var channel = await connection.CreateChannelAsync(
                        new CreateChannelOptions(
                            publisherConfirmationsEnabled: true,
                            publisherConfirmationTrackingEnabled: true),
                        cancellationToken: stoppingToken);

                    await channel.ExchangeDeclareAsync(
                        exchange: "orders.main.exchange",
                        type: ExchangeType.Direct,
                        durable: true,
                        cancellationToken: stoppingToken);

                    while (!stoppingToken.IsCancellationRequested)
                    {
                        activeMessageId = null;
                        var result = await _repository.ProcessNextAsync(
                            async (message, cancellationToken) =>
                            {
                                activeMessageId = message.MessageId;
                                try
                                {
                                    await PublishAsync(channel, message, cancellationToken);
                                }
                                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                                {
                                    throw;
                                }
                                catch (Exception ex)
                                {
                                    _logger.LogError(ex,
                                        "Failed to publish Outbox message {MessageId}.", message.MessageId);
                                    throw;
                                }
                            },
                            stoppingToken);

                        if (result.Message is null)
                        {
                            await Task.Delay(PollInterval, stoppingToken);
                        }
                        else if (result.PublishError is not null)
                        {
                            break;
                        }
                        else
                        {
                            _logger.LogInformation(
                                "Outbox message {MessageId} published successfully.",
                                result.Message.MessageId);
                        }
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Outbox processing cycle failed. MessageId: {MessageId}", activeMessageId);
                }

                await Task.Delay(PollInterval, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }

        _logger.LogInformation("Outbox Publisher stopped.");
    }

    private static async Task PublishAsync(
        IChannel channel,
        OutboxMessage message,
        CancellationToken cancellationToken)
    {
        var properties = new BasicProperties
        {
            MessageId = message.MessageId,
            Type = message.MessageType,
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent,
            Timestamp = new AmqpTimestamp(DateTimeOffset.UtcNow.ToUnixTimeSeconds())
        };

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(PublishTimeout);

        try
        {
            await channel.BasicPublishAsync(
                exchange: "orders.main.exchange",
                routingKey: "orders.process",
                mandatory: true,
                basicProperties: properties,
                body: Encoding.UTF8.GetBytes(message.Payload),
                cancellationToken: timeout.Token);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("Timed out waiting for RabbitMQ publication confirmation.", ex);
        }
    }
}
