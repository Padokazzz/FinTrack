using FinTrack.Infrastructure.Messaging;
using Microsoft.Extensions.Configuration;

namespace FinTrack.Tests.Messaging;

public sealed class RabbitMqConnectionTests
{
    [Fact]
    public void HostedEndpointUsesTlsAndItsOwnVirtualHost()
    {
        var client = RabbitMqConnection.Create(Settings("amqps://worker:example@broker.example.test/pilot"));

        Assert.True(client.Ssl.Enabled);
        Assert.Equal("broker.example.test", client.HostName);
        Assert.Equal("broker.example.test", client.Ssl.ServerName);
        Assert.Equal("pilot", client.VirtualHost);
        Assert.Equal("worker", client.UserName);
    }

    [Fact]
    public void PlaintextHostedEndpointIsRejected()
    {
        Assert.Throws<InvalidOperationException>(() =>
            RabbitMqConnection.Create(Settings("amqp://broker.example.test/pilot")));
    }

    private static IConfiguration Settings(string uri) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["Uri"] = uri })
        .Build();
}
