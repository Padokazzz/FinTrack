using System.Diagnostics;
using System.Text.Json;
using FinTrack.Application.Events;
using FinTrack.Application.Interfaces.Services;
using FinTrack.Application.Services;
using FinTrack.Infrastructure.Data;
using FinTrack.Infrastructure.Messaging;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Infrastructure.Reports;

public sealed class CsvReportService(FinTrackDbContext db, ITransactionService transactions)
{
    public async Task<Guid> RequestAsync(Guid userId, int month, int year, CancellationToken ct)
    {
        var id = Guid.NewGuid();
        var now = DateTime.UtcNow;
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

    public async Task GenerateAsync(Guid id, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var rows = await db.CsvReports.FromSqlInterpolated($"""
            SELECT * FROM "CsvReports" WHERE "Id" = {id} FOR UPDATE
            """).ToListAsync(ct);
        var report = rows.SingleOrDefault();
        if (report is null || report.Failed || report.Content is not null || report.ExpiresAt <= DateTime.UtcNow)
            return;

        report.Content = await TransactionCsv.GenerateAsync(transactions, report.UserId, report.Month, report.Year, ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    public Task MarkFailedAsync(Guid id, CancellationToken ct) =>
        db.CsvReports.Where(report => report.Id == id && report.Content == null)
            .ExecuteUpdateAsync(update => update.SetProperty(report => report.Failed, true), ct);

    public Task DeleteExpiredAsync(CancellationToken ct) =>
        db.CsvReports.Where(report => report.ExpiresAt <= DateTime.UtcNow).ExecuteDeleteAsync(ct);
}
