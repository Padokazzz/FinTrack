using System.Diagnostics;
using System.Text.Json;
using FinTrack.Application.Events;
using FinTrack.Application.Interfaces.Services;
using FinTrack.Application.Services;
using FinTrack.Infrastructure.Data;
using FinTrack.Infrastructure.Messaging;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Infrastructure.Reports;

public sealed class CsvReportService(FinTrackDbContext db, ITransactionService transactions, MessageIntegrity integrity)
{
    public async Task<Guid> RequestAsync(Guid userId, int month, int year, CancellationToken ct)
    {
        var id = Guid.NewGuid();
        var timestamp = DateTime.UtcNow;
        var now = timestamp.AddTicks(-(timestamp.Ticks % 10));
        var start = new DateOnly(year, month, 1);
        var message = new ReportRequested(id, userId, start, start.AddMonths(1).AddDays(-1), now,
            Activity.Current?.TraceId.ToString() ?? id.ToString("N"));
        db.CsvReports.Add(new CsvReport { Id = id, UserId = userId, Month = month, Year = year, ExpiresAt = now.AddDays(1) });
        db.OutboxMessages.Add(new OutboxMessage
        {
            Id = id, UserId = userId, EventType = ReportRequested.EventType, CorrelationId = message.CorrelationId,
            Payload = JsonSerializer.Serialize(message, JsonSerializerOptions.Web), CreatedAt = now, NextAttemptAt = now
        });
        await db.SaveChangesAsync(ct);
        return id;
    }

    public async Task GenerateAsync(ReportRequested message, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var rows = await db.CsvReports.FromSqlInterpolated($"""
            SELECT * FROM "CsvReports" WHERE "Id" = {message.ReportId} FOR UPDATE
            """).ToListAsync(ct);
        var report = rows.SingleOrDefault();
        if (report is null || report.Failed || report.Content is not null || report.ExpiresAt <= DateTime.UtcNow)
            return;

        if (report.UserId != message.UserId || report.Month != message.PeriodStart.Month
            || report.Year != message.PeriodStart.Year || report.ExpiresAt != message.RequestedAt.AddDays(1))
            throw new InvalidOperationException("Stored export metadata does not match the signed request.");

        report.Content = await TransactionCsv.GenerateAsync(transactions, report.UserId, report.Month, report.Year, ct);
        report.Signature = SignFile(report);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    public bool HasValidFile(CsvReport report) => integrity.Enabled && report.Signature is not null
        && MessageIntegrity.Matches(report.Signature, SignFile(report));

    private byte[] SignFile(CsvReport report) => integrity.Sign("csv-v1", report.Content!,
        report.Id.ToString("D"), report.UserId.ToString("D"),
        FormattableString.Invariant($"{report.Year:D4}-{report.Month:D2}"),
        FormattableString.Invariant($"{report.ExpiresAt.Ticks}"));

    public Task MarkFailedAsync(Guid id, CancellationToken ct) =>
        db.CsvReports.Where(report => report.Id == id && report.Content == null)
            .ExecuteUpdateAsync(update => update.SetProperty(report => report.Failed, true), ct);

    public Task DeleteExpiredAsync(CancellationToken ct) =>
        db.CsvReports.Where(report => report.ExpiresAt <= DateTime.UtcNow).ExecuteDeleteAsync(ct);
}
