using System.Text.Json.Serialization;

namespace FinTrack.Application.DTOs.Accounts;

public record AdjustAccountBalanceRequest(
    [property: JsonRequired] decimal Balance,
    [property: JsonRequired] decimal ExpectedBalance);
