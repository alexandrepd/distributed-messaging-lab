
using Microsoft.Data.SqlClient;
using Messaging.Consumer.Models;

namespace Messaging.Consumer.Data;

public sealed class SqlMessageRepository
{
    private readonly string _connectionString;

    public SqlMessageRepository(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "SQL connection string is required.",
                nameof(connectionString));
        }

        _connectionString = connectionString;
    }

    public async Task<bool> ProcessOrderAsync(
        OrderMessage order,
        CancellationToken cancellationToken = default)
    {
        await using var connection =
            new SqlConnection(_connectionString);

        await connection.OpenAsync(cancellationToken);

        await using var transaction =
            (SqlTransaction)await connection.BeginTransactionAsync(
                cancellationToken);

        try
        {
            // 1. Register MessageId.

            const string insertMessageSql = """
                INSERT INTO dbo.ProcessedMessages
                    (MessageId, ProcessedAt)
                VALUES
                    (@MessageId, SYSUTCDATETIME());
                """;

            await using (var command = new SqlCommand(
                insertMessageSql,
                connection,
                transaction))
            {
                command.Parameters.AddWithValue(
                    "@MessageId",
                    order.MessageId);

                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            // 2. Register business operation.

            const string insertOrderSql = """
                INSERT INTO dbo.Orders
                    (OrderId, MessageId, Amount, CreatedAt)
                VALUES
                    (@OrderId, @MessageId, @Amount, @CreatedAt);
                """;

            await using (var command = new SqlCommand(
                insertOrderSql,
                connection,
                transaction))
            {
                command.Parameters.AddWithValue(
                    "@OrderId",
                    order.OrderId);

                command.Parameters.AddWithValue(
                    "@MessageId",
                    order.MessageId);

                command.Parameters.AddWithValue(
                    "@Amount",
                    order.Amount);

                command.Parameters.AddWithValue(
                    "@CreatedAt",
                    order.CreatedAt);

                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            // 3. Commit transaction.

            await transaction.CommitAsync(cancellationToken);

            return true;
        }
        catch (SqlException ex) when (
            (ex.Number == 2627 || ex.Number == 2601) &&
            ex.Message.Contains(
                "PK_ProcessedMessages",
                StringComparison.OrdinalIgnoreCase))
        {
            // MessageId already exists.

            await transaction.RollbackAsync(CancellationToken.None);

            return false;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }
}
