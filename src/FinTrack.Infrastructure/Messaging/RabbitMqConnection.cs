using Microsoft.Extensions.Configuration;
using RabbitMQ.Client;

namespace FinTrack.Infrastructure.Messaging;

public static class RabbitMqConnection
{
    public static ConnectionFactory Create(IConfiguration configuration)
    {
        var factory = new ConnectionFactory
        {
            AutomaticRecoveryEnabled = false,
            RequestedConnectionTimeout = TimeSpan.FromSeconds(2)
        };

        if (configuration["Uri"] is { Length: > 0 } endpoint)
        {
            if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || uri.Scheme != "amqps"
                || string.IsNullOrWhiteSpace(uri.Host))
                throw new InvalidOperationException("RabbitMq:Uri must be an AMQPS URL.");

            factory.Uri = uri;
            return factory;
        }

        factory.HostName = configuration["Host"] ?? "localhost";
        factory.Port = configuration.GetValue("Port", 5672);
        factory.UserName = configuration["Username"] ?? "fintrack";
        factory.Password = configuration["Password"] ?? string.Empty;
        return factory;
    }
}
