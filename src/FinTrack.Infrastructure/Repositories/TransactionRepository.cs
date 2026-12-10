using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using FinTrack.Application.DTOs.Reports;
using FinTrack.Application.Events;
using FinTrack.Infrastructure.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using FinTrack.Application.DTOs.Transactions;
using FinTrack.Application.Interfaces.Repositories;
using FinTrack.Domain.Entities;
using FinTrack.Domain.Enums;
using FinTrack.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Infrastructure.Repositories;

public class TransactionRepository : ITransactionRepository
{
    private static readonly JsonSerializerOptions EventJson = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter<TransactionType>(JsonNamingPolicy.CamelCase) }
    };

    private readonly FinTrackDbContext _context;
    private readonly ILogger<TransactionRepository> _logger;
    private readonly bool _outboxEnabled;

    public TransactionRepository(FinTrackDbContext context, IConfiguration configuration,
        ILogger<TransactionRepository> logger)
    {
        _context = context;
        _logger = logger;
        _outboxEnabled = configuration.GetValue<bool>("RabbitMq:Enabled");
    }

    public Task<List<Transaction>> GetFilteredAsync(
        Guid userId,
        int? month,
        int? year,
        TransactionType? type,
        Guid? categoryId,
        CancellationToken cancellationToken = default)
    {
        return Filter(userId, month, year, type, categoryId)
            .Include(transaction => transaction.Account)
            .Include(transaction => transaction.Category)
            .OrderByDescending(transaction => transaction.Date)
            .ToListAsync(cancellationToken);
    }

    private IQueryable<Transaction> Filter(Guid userId, int? month, int? year, TransactionType? type, Guid? categoryId)
    {
        var query = _context.Transactions
            .AsNoTracking()
            .Where(transaction => transaction.UserId == userId);
    
        if (month.HasValue)
        {
            query = query.Where(transaction => transaction.Date.Month == month.Value);
        }
    
        if (year.HasValue)
        {
            query = query.Where(transaction => transaction.Date.Year == year.Value);
        }
    
        if (type.HasValue)
        {
            query = query.Where(transaction => transaction.Type == type.Value);
        }
    
        if (categoryId.HasValue)
        {
            query = query.Where(transaction => transaction.CategoryId == categoryId.Value);
        }
    
        return query;
    }

    public async Task<(List<Transaction> Items, int TotalCount)> GetPageAsync(
        Guid userId, int? month, int? year, TransactionType? type, Guid? categoryId, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = Filter(userId, month, year, type, categoryId);
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Include(transaction => transaction.Account)
            .Include(transaction => transaction.Category)
            .OrderByDescending(transaction => transaction.Date)
            .ThenByDescending(transaction => transaction.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public Task<List<CategoryTotal>> GetCategoryTotalsAsync(
        Guid userId, TransactionFilterRequest filter, CancellationToken cancellationToken) =>
        Filter(userId, filter.Month, filter.Year, filter.Type, filter.CategoryId)
            .GroupBy(transaction => new { transaction.CategoryId, transaction.Category.Name, transaction.Type })
            .OrderByDescending(group => group.Sum(transaction => transaction.Amount))
            .ThenBy(group => group.Key.Name)
            .ThenBy(group => group.Key.CategoryId)
            .Select(group => new CategoryTotal(group.Key.CategoryId, group.Key.Name,
                group.Key.Type, group.Sum(transaction => transaction.Amount), group.Count()))
            .ToListAsync(cancellationToken);

    public async Task<(decimal Income, decimal Expense)> GetMonthlyTotalsAsync(
        Guid userId, int month, int year, CancellationToken cancellationToken)
    {
        var totals = await Filter(userId, month, year, null, null)
            .GroupBy(transaction => transaction.UserId)
            .Select(group => new
            {
                Income = group.Sum(transaction => transaction.Type == TransactionType.Income ? transaction.Amount : 0m),
                Expense = group.Sum(transaction => transaction.Type == TransactionType.Expense ? transaction.Amount : 0m)
            })
            .SingleOrDefaultAsync(cancellationToken);

        return (totals?.Income ?? 0m, totals?.Expense ?? 0m);
    }

    public Task<Transaction?> GetByIdAndUserIdAsync(
        Guid id,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return _context.Transactions
            .Include(transaction => transaction.Account)
            .Include(transaction => transaction.Category)
            .FirstOrDefaultAsync(transaction => transaction.Id == id && transaction.UserId == userId, cancellationToken);
    }

    public async Task AddAsync(Transaction transaction, CancellationToken cancellationToken = default)
    {
        await _context.Transactions.AddAsync(transaction, cancellationToken);
        if (!_outboxEnabled)
            return;

        var eventId = Guid.NewGuid();
        var correlationId = Activity.Current?.TraceId.ToString() ?? eventId.ToString("N");
        var createdAt = DateTime.UtcNow;
        var message = new TransactionCreated(eventId, correlationId, transaction.UserId,
            transaction.Id, transaction.Type, transaction.Amount, "BRL", transaction.CategoryId,
            transaction.Date, createdAt);

        _context.OutboxMessages.Add(new OutboxMessage
        {
            Id = eventId,
            UserId = transaction.UserId,
            EventType = TransactionCreated.EventType,
            CorrelationId = correlationId,
            Payload = JsonSerializer.Serialize(message, EventJson),
            CreatedAt = createdAt,
            NextAttemptAt = createdAt
        });

        _logger.LogDebug("Staged outbox event {EventId} for correlation {CorrelationId}", eventId, correlationId);
    }

    public void Update(Transaction transaction)
    {
        _context.Transactions.Update(transaction);
    }

    public void Delete(Transaction transaction)
    {
        _context.Transactions.Remove(transaction);
    }
}
