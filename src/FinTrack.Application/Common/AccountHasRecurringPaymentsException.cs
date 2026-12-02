namespace FinTrack.Application.Common;

public sealed class AccountHasRecurringPaymentsException() : Exception(Explanation)
{
    public const string Explanation =
        "Change the payment account of the linked recurring bills or delete their schedules before deleting this account.";
    public const string Code = "account_has_recurring_payments";
}
