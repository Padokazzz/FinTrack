namespace FinTrack.Application.Events;

public sealed record ReportRequested(Guid ReportId, Guid UserId, DateOnly PeriodStart, DateOnly PeriodEnd,
    DateTime RequestedAt, string CorrelationId)
{
    public const string EventType = "report.requested.v1";

    public Guid EventId => ReportId;
    public string Format => "csv";
    public int Version => 1;
}
