namespace Messaging.Consumer.Models;

public sealed record OrderMessage(
    string MessageId,
    int OrderId,
    decimal Amount,
    DateTimeOffset CreatedAt
);