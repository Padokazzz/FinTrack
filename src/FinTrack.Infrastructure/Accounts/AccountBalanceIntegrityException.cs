namespace FinTrack.Infrastructure.Accounts;

public sealed class AccountBalanceIntegrityException()
    : InvalidOperationException("The account balance could not be verified. The operation was not saved.");
