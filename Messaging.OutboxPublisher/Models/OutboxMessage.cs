
namespace Messaging.OutboxPublisher.Models;

public sealed class OutboxMessage
{
    public long Id { get; set; }

    public string MessageId { get; set; } = string.Empty;

    public string MessageType { get; set; } = string.Empty;

    public string Payload { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public DateTime? PublishedAt { get; set; }

    public int RetryCount { get; set; }

    public string? Error { get; set; }
}
