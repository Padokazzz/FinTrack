using System.Security.Cryptography;
using System.Text;
using FinTrack.Domain.Entities;

namespace FinTrack.Infrastructure.Accounts;

public sealed class AccountBalanceIntegrity(byte[] masterKey)
{
    public const string SignatureProperty = "BalanceSignature";

    private readonly byte[] key = HMACSHA256.HashData(masterKey, "fintrack:account-balance:key:v1"u8);

    public byte[] Sign(Account account) => Sign(account.Id, account.UserId, account.InitialBalance, account.CurrentBalance);

    public byte[] Sign(Guid accountId, Guid ownerId, decimal initialBalance, decimal currentBalance)
    {
        var payload = FormattableString.Invariant($"fintrack:account-balance:v1|{accountId:D}|{ownerId:D}|{initialBalance:0.00}|{currentBalance:0.00}");
        return HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(payload));
    }

    public static bool Check(byte[] signature, byte[] expected) =>
        signature.Length == 32 && CryptographicOperations.FixedTimeEquals(signature, expected);
}
