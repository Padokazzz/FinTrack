using FinTrack.Domain.Entities;

namespace FinTrack.Application.Interfaces.Repositories;

public interface IAccountRepository
{
    Task<List<Account>> GetAllByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<(decimal TotalBalance, int AccountsCount)> GetOverallBalanceAsync(
        Guid userId, CancellationToken cancellationToken);

    Task<Account?> GetByIdAndUserIdAsync(Guid id, Guid userId, CancellationToken cancellationToken = default);

    Task AddAsync(Account account, CancellationToken cancellationToken = default);

    void Update(Account account);

    Task<bool> HasRecurringPaymentsAsync(Guid id, Guid userId, CancellationToken cancellationToken);

    void Delete(Account account);
}