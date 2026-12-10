using Microsoft.Extensions.Configuration;
using RabbitMQ.Client;

namespace FinTrack.Infrastructure.Messaging;

public static class RabbitMqConnection
{
    public static ConnectionFactory Create(IConfiguration configuration) => new()
    {
        HostName = configuration["Host"] ?? "localhost",
        Port = configuration.GetValue("Port", 5672),
        UserName = configuration["Username"] ?? "fintrack",
        Password = configuration["Password"] ?? string.Empty,
        AutomaticRecoveryEnabled = false,
        RequestedConnectionTimeout = TimeSpan.FromSeconds(2)
    };
}
