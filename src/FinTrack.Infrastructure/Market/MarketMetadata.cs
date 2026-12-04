namespace FinTrack.Infrastructure.Market;

internal static class MarketMetadata
{
    public static string? Name(params string?[] names)
    {
        var name = names.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x))?.Trim();
        return name is { Length: > 200 } ? name[..200] : name;
    }

    public static decimal? Amount(decimal? value) =>
        value is >= 0 and < 100_000_000_000_000_000_000m ? value : null;

    public static string? Logo(string? value) =>
        value is { Length: <= 500 }
        && Uri.TryCreate(value, UriKind.Absolute, out var url)
        && url.Scheme == Uri.UriSchemeHttps && url.IsDefaultPort && url.UserInfo.Length == 0
        && url.Host == "icons.brapi.dev" ? url.AbsoluteUri : null;

    public static string? Category(string? configured, string symbol, string? providerType)
    {
        foreach (var entry in (configured ?? "").Split(',', StringSplitOptions.TrimEntries))
        {
            var pair = entry.Split('=', 2, StringSplitOptions.TrimEntries);
            if (pair.Length == 2 && pair[0].Equals(symbol, StringComparison.OrdinalIgnoreCase))
                return KnownCategory(pair[1]);
        }

        return KnownCategory(providerType);
    }

    private static string? KnownCategory(string? value) => value?.ToUpperInvariant() switch
    {
        "STOCK" or "EQUITY" => "stock",
        "ETF" => "etf",
        "FII" => "fii",
        "FUND" or "MUTUALFUND" => "fund",
        "FIXEDINCOME" or "BOND" => "fixedIncome",
        _ => null
    };
}
