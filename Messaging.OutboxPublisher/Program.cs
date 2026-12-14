
using Messaging.OutboxPublisher.Data;
using Messaging.OutboxPublisher.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using System.Text;

var builder = Host.CreateApplicationBuilder(
    new HostApplicationBuilderSettings
    {
        Args = args,
        ContentRootPath = AppContext.BaseDirectory
    });

var configuration = builder.Configuration;

// SQL Server
var connectionString = GetRequiredSetting(
    configuration,
    "ConnectionStrings:RabbitMQLab");

// RabbitMQ
var rabbitConfig = configuration.GetSection("RabbitMq");

var factory = new ConnectionFactory
{
    HostName = GetRequiredSetting(configuration, "RabbitMq:Host"),
    Port = int.Parse(GetRequiredSetting(configuration, "RabbitMq:Port")),
    UserName = GetRequiredSetting(configuration, "RabbitMq:UserName"),
    Password = GetRequiredSetting(configuration, "RabbitMq:Password"),
    VirtualHost = rabbitConfig["VirtualHost"] ?? "/"
};

// Register SQL Repository
builder.Services.AddSingleton(
    new OutboxRepository(connectionString));

// The background service creates and reconnects the RabbitMQ connection.
builder.Services.AddSingleton(factory);

// Register Background Service
builder.Services.AddHostedService<OutboxBackgroundService>();

// Logging
builder.Logging.AddConsole();

var host = builder.Build();

await host.RunAsync();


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
            "set it in local development configuration or with dotnet user-secrets.");
    }

    return value;
}
