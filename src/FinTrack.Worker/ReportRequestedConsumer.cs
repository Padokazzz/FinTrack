using System.Text.Json;
using FinTrack.Application.Events;
using FinTrack.Infrastructure.Messaging;
using FinTrack.Infrastructure.Reports;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace FinTrack.Worker;

internal sealed class ReportRequestedConsumer(
    IServiceScopeFactory scopeFactory, ConnectionFactory connectionFactory, ILogger<ReportRequestedConsumer> logger)
    : RabbitConsumer<ReportRequested>(scopeFactory, connectionFactory, logger, ReportMessaging.Queue)
{
    protected override TimeSpan ProcessingTimeout => TimeSpan.FromMinutes(2);

    protected override Task DeclareAsync(IChannel channel, CancellationToken ct) =>
        ReportMessaging.DeclareAsync(channel, ct);

    protected override async Task ProcessAsync(IServiceProvider services, ReportRequested message, CancellationToken ct)
    {
        await services.GetRequiredService<CsvReportService>().GenerateAsync(message.ReportId, ct);
        logger.LogInformation("Processed CSV request {EventId} for correlation {CorrelationId}", message.EventId, message.CorrelationId);
    }

    protected override Task OnFailureAsync(IServiceProvider services, ReportRequested message, CancellationToken ct) =>
        services.GetRequiredService<CsvReportService>().MarkFailedAsync(message.ReportId, ct);

    protected override ReportRequested ReadMessage(BasicDeliverEventArgs delivery)
    {
        var message = JsonSerializer.Deserialize<ReportRequested>(delivery.Body.Span, JsonSerializerOptions.Web);
        var properties = delivery.BasicProperties;
        if (message is null || message.UserId == Guid.Empty || message.ReportId == Guid.Empty
            || message.RequestedAt.Kind != DateTimeKind.Utc || message.PeriodEnd < message.PeriodStart
            || string.IsNullOrWhiteSpace(message.CorrelationId) || message.CorrelationId != properties.CorrelationId
            || properties.Type != ReportRequested.EventType
            || !Guid.TryParse(properties.MessageId, out var id) || id != message.ReportId)
            throw new JsonException("The delivery does not match the report.requested.v1 contract.");

        return message;
    }
}
