using System.Text.Json;
using FinTrack.Application.Events;
using FinTrack.Domain.Entities;
using FinTrack.Domain.Enums;
using FinTrack.Infrastructure.Data;
using FinTrack.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace FinTrack.Tests.Messaging;

public sealed class TransactionOutboxTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AddingTransactionStagesOutboxWhenEnabled(bool enabled)
    {
        var options = new DbContextOptionsBuilder<FinTrackDbContext>()
            .UseNpgsql("Host=localhost;Database=fintrack_test")
            .Options;
        await using var db = new FinTrackDbContext(options);
        var config = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["RabbitMq:Enabled"] = enabled.ToString() }).Build();
        var repository = new TransactionRepository(db, config, NullLogger<TransactionRepository>.Instance);
        var transaction = new Transaction
        {
            UserId = Guid.NewGuid(),
            AccountId = Guid.NewGuid(),
            CategoryId = Guid.NewGuid(),
            Type = TransactionType.Expense,
            Date = DateTime.UtcNow,
            Amount = 42.50m
        };

        await repository.AddAsync(transaction);

        Assert.Equal(EntityState.Added, db.Entry(transaction).State);
        var outbox = db.OutboxMessages.Local;
        if (!enabled)
        {
            Assert.Empty(outbox);
            return;
        }

        var message = Assert.Single(outbox);
        Assert.Equal(EntityState.Added, db.Entry(message).State);
        Assert.Equal(TransactionCreated.EventType, message.EventType);
        Assert.Equal(transaction.UserId, message.UserId);
        Assert.Null(message.ProcessedAt);
        Assert.Equal(0, message.RetryCount);
        Assert.Equal(message.CreatedAt, message.NextAttemptAt);

        using var json = JsonDocument.Parse(message.Payload);
        var payload = json.RootElement;
        Assert.Equal(message.Id, payload.GetProperty("eventId").GetGuid());
        Assert.Equal(message.CorrelationId, payload.GetProperty("correlationId").GetString());
        Assert.Equal(1, payload.GetProperty("version").GetInt32());
        Assert.Equal(transaction.Id, payload.GetProperty("transactionId").GetGuid());
        Assert.Equal(transaction.CategoryId, payload.GetProperty("categoryId").GetGuid());
        Assert.Equal(transaction.Amount, payload.GetProperty("amount").GetDecimal());
        Assert.Equal("expense", payload.GetProperty("type").GetString());
        Assert.Equal("BRL", payload.GetProperty("currency").GetString());
        Assert.Equal(transaction.Date, payload.GetProperty("occurredAt").GetDateTime());
    }
}
