
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using System.Data;
using System.Text.Json;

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
// ======================================================
// ORDER CREATION
// ======================================================

// Identificador novo para o Lab 10.
var messageId = $"LAB10-ORDER-{Guid.NewGuid():N}";

var order = new
{
    MessageId = messageId,
    OrderId = Random.Shared.Next(10000, int.MaxValue),
    Amount = 500.00m,
    CreatedAt = DateTimeOffset.UtcNow
};

// Serialização JSON.
var payload = JsonSerializer.Serialize(order);

// ======================================================
// TRANSACTIONAL OUTBOX
// ======================================================

await using var connection = new SqlConnection(connectionString);

await connection.OpenAsync();

await using var transaction =
    (SqlTransaction)await connection.BeginTransactionAsync();

try
{
    // --------------------------------------------------
    // INSERT ORDER
    // --------------------------------------------------

    const string insertOrderSql = """
        INSERT INTO dbo.Orders
        (
            OrderId,
            MessageId,
            Amount,
            CreatedAt
        )
        VALUES
        (
            @OrderId,
            @MessageId,
            @Amount,
            @CreatedAt
        );
        """;

    await using (var command = new SqlCommand(
        insertOrderSql,
        connection,
        transaction))
    {
        command.Parameters.Add("@OrderId", SqlDbType.Int)
            .Value = order.OrderId;

        command.Parameters.Add("@MessageId", SqlDbType.NVarChar, 100)
            .Value = order.MessageId;

        command.Parameters.Add("@Amount", SqlDbType.Decimal)
            .Value = order.Amount;

        command.Parameters["@Amount"].Precision = 18;
        command.Parameters["@Amount"].Scale = 2;

        command.Parameters.Add("@CreatedAt", SqlDbType.DateTimeOffset)
            .Value = order.CreatedAt;

        await command.ExecuteNonQueryAsync();
    }

    // --------------------------------------------------
    // INSERT OUTBOX MESSAGE
    // --------------------------------------------------

    const string insertOutboxSql = """
        INSERT INTO dbo.OutboxMessages
        (
            MessageId,
            MessageType,
            Payload
        )
        VALUES
        (
            @MessageId,
            @MessageType,
            @Payload
        );
        """;

    await using (var command = new SqlCommand(
        insertOutboxSql,
        connection,
        transaction))
    {
        command.Parameters.Add("@MessageId", SqlDbType.NVarChar, 100)
            .Value = messageId;

        command.Parameters.Add("@MessageType", SqlDbType.NVarChar, 200)
            .Value = "OrderCreated";

        command.Parameters.Add("@Payload", SqlDbType.NVarChar, -1)
            .Value = payload;

        await command.ExecuteNonQueryAsync();
    }

    // --------------------------------------------------
    // COMMIT TRANSACTION
    // --------------------------------------------------

    await transaction.CommitAsync();

    Console.WriteLine("[Producer] Transaction committed successfully.");

    Console.WriteLine(
        $"[Producer] Order created: {order.OrderId}");

    Console.WriteLine(
        $"[Producer] Outbox message created: {messageId}");
}
catch (Exception ex)
{
    await transaction.RollbackAsync();

    Console.WriteLine(
        $"[Producer] Transaction rolled back: {ex.Message}");

    throw;
}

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
