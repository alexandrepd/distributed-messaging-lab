using Microsoft.Data.SqlClient;
using Messaging.OutboxPublisher.Models;
using System.Data;

namespace Messaging.OutboxPublisher.Data;

public sealed class OutboxRepository
{
    private readonly string _connectionString;

    public OutboxRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<(OutboxMessage? Message, Exception? PublishError)> ProcessNextAsync(
        Func<OutboxMessage, CancellationToken, Task> publishAsync,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction =
            (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);

        var message = await GetPendingMessageAsync(connection, transaction, cancellationToken);
        if (message is null)
        {
            await transaction.CommitAsync(cancellationToken);
            return (null, null);
        }

        Exception? publishError = null;
        try
        {
            await publishAsync(message, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            publishError = ex;
        }

        if (publishError is null)
        {
            await MarkAsPublishedAsync(connection, transaction, message.Id, cancellationToken);
        }
        else
        {
            await MarkAsFailedAsync(connection, transaction, message.Id, publishError.Message, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return (message, publishError);
    }

    private static async Task<OutboxMessage?> GetPendingMessageAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (1)
                Id, MessageId, MessageType, Payload, CreatedAt, PublishedAt, RetryCount, Error
            FROM dbo.OutboxMessages WITH (UPDLOCK, READPAST, READCOMMITTEDLOCK)
            WHERE PublishedAt IS NULL
            ORDER BY CreatedAt ASC, Id ASC;
            """;

        await using var command = new SqlCommand(sql, connection, transaction);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new OutboxMessage
        {
            Id = reader.GetInt64(0),
            MessageId = reader.GetString(1),
            MessageType = reader.GetString(2),
            Payload = reader.GetString(3),
            CreatedAt = reader.GetDateTime(4),
            PublishedAt = reader.IsDBNull(5) ? null : reader.GetDateTime(5),
            RetryCount = reader.GetInt32(6),
            Error = reader.IsDBNull(7) ? null : reader.GetString(7)
        };
    }

    private static async Task MarkAsPublishedAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        long id,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.OutboxMessages
            SET PublishedAt = SYSUTCDATETIME(),
                Error = NULL
            WHERE Id = @Id
              AND PublishedAt IS NULL;
            """;

        await using var command = new SqlCommand(sql, connection, transaction);
        command.Parameters.Add("@Id", SqlDbType.BigInt).Value = id;
        if (await command.ExecuteNonQueryAsync(cancellationToken) != 1)
        {
            throw new InvalidOperationException($"Could not mark Outbox message {id} as published.");
        }
    }

    private static async Task MarkAsFailedAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        long id,
        string error,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.OutboxMessages
            SET RetryCount = RetryCount + 1,
                Error = @Error
            WHERE Id = @Id
              AND PublishedAt IS NULL;
            """;

        await using var command = new SqlCommand(sql, connection, transaction);
        command.Parameters.Add("@Id", SqlDbType.BigInt).Value = id;
        command.Parameters.Add("@Error", SqlDbType.NVarChar, 2000).Value =
            error.Length > 2000 ? error[..2000] : error;
        if (await command.ExecuteNonQueryAsync(cancellationToken) != 1)
        {
            throw new InvalidOperationException($"Could not record failure for Outbox message {id}.");
        }
    }
}
