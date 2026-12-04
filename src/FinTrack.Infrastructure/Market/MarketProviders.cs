using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using FinTrack.Domain.Entities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace FinTrack.Infrastructure.Market;

public interface IMarketDataProvider
{
    string Source { get; }
    TimeSpan Interval { get; }
    Task<IReadOnlyList<MarketObservation>> ReadAsync(CancellationToken ct);
}

public class BcbMarketProvider(HttpClient client, TimeProvider clock, IConfiguration configuration,
    ILogger<BcbMarketProvider> logger) : IMarketDataProvider
{
    private static readonly BcbSeries[] Series =
    [
        new(432, "SELIC-META", "Meta Selic", "PCT_AA", 45),
        new(1, "USD-BRL-PTAX", "Dólar PTAX · venda", "BRL", 365),
        new(433, "IPCA-MENSAL", "IPCA mensal", "PCT_AM", 730)
    ];

    public string Source => "BCB SGS";
    public TimeSpan Interval => TimeSpan.FromHours(12);

    public async Task<IReadOnlyList<MarketObservation>> ReadAsync(CancellationToken ct)
    {
        if (!bool.TryParse(configuration["Market:BcbEnabled"], out var enabled) || !enabled)
            return [];

        var now = clock.GetUtcNow();
        var results = await Task.WhenAll(Series.Select(series => ReadSeriesAsync(series, now, ct)));
        var points = results.SelectMany(x => x).ToArray();
        if (points.Length == 0)
            throw new HttpRequestException("No configured SGS series returned observations.");

        return points;
    }

    private async Task<MarketObservation[]> ReadSeriesAsync(BcbSeries series, DateTimeOffset now, CancellationToken ct)
    {
        try
        {
            var end = now.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            var start = now.AddDays(-series.Days).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            var points = await client.GetFromJsonAsync<BcbPoint[]>(
                $"dados/serie/bcdata.sgs.{series.Id}/dados?formato=json&dataInicial={start}&dataFinal={end}", ct) ?? [];
            return points.Select(point => new MarketObservation
            {
                Source = Source, Symbol = series.Symbol, Name = series.Name, Category = "indicator", Unit = series.Unit,
                Value = decimal.Parse(point.Valor, NumberStyles.Number, CultureInfo.InvariantCulture),
                ObservedAt = DateTimeOffset.ParseExact(point.Data, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal),
                FetchedAt = now
            }).ToArray();
        }
        catch (Exception exception) when (!ct.IsCancellationRequested &&
            exception is HttpRequestException or System.Text.Json.JsonException or FormatException or OperationCanceledException)
        {
            logger.LogWarning("Não foi possível atualizar a série SGS {Id} ({ErrorType}).", series.Id, exception.GetType().Name);
            return [];
        }
    }

    private record BcbSeries(int Id, string Symbol, string Name, string Unit, int Days);
    private record BcbPoint(string Data, string Valor);
}

public class BrapiMarketProvider(HttpClient client, TimeProvider clock, IConfiguration configuration) : IMarketDataProvider
{
    private static readonly HashSet<string> PublicSymbols = ["PETR4", "MGLU3", "VALE3", "ITUB4"];

    internal static bool IsPublicSymbol(string symbol) => PublicSymbols.Contains(symbol);

    public string Source => "brapi";
    public TimeSpan Interval => TimeSpan.FromMinutes(ReadInt("Market:BrapiIntervalMinutes", 120, 30, 1440));

    public async Task<IReadOnlyList<MarketObservation>> ReadAsync(CancellationToken ct)
    {
        var token = configuration["Market:BrapiToken"];
        if (!bool.TryParse(configuration["Market:BrapiEnabled"], out var enabled) || !enabled)
            return [];

        var requestBudget = ReadInt("Market:BrapiMonthlyRequests", 1000, 1, 100_000);
        var maxRuns = (int)Math.Ceiling(31 * 24 * 60 / Interval.TotalMinutes) + 1;
        var symbols = (configuration["Market:BrapiSymbols"] ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.ToUpperInvariant()).Distinct().ToArray();
        if (symbols.Length > 25 || symbols.Length > requestBudget / maxRuns)
            throw new InvalidOperationException("The configured symbols and interval exceed the market request budget.");

        if (string.IsNullOrWhiteSpace(token) && symbols.Any(symbol => !PublicSymbols.Contains(symbol)))
            throw new InvalidOperationException("The configured brapi symbols require an API token.");

        var observations = new List<MarketObservation>();
        foreach (var symbol in symbols)
        {
            if (!Regex.IsMatch(symbol, "^[A-Z0-9]{1,12}$"))
                throw new InvalidOperationException("A configured market symbol is invalid.");

            using var request = new HttpRequestMessage(HttpMethod.Get, $"api/quote/{symbol}");
            if (!string.IsNullOrWhiteSpace(token))
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await client.SendAsync(request, ct);
            response.EnsureSuccessStatusCode();

            var payload = await response.Content.ReadFromJsonAsync<BrapiResponse>(cancellationToken: ct);
            var quote = payload?.Results.SingleOrDefault(x => x.Symbol == symbol);
            if (quote is null || quote.RegularMarketPrice <= 0 || quote.Currency != "BRL"
                || quote.RegularMarketTime is null || quote.RegularMarketTime > clock.GetUtcNow())
                continue;

            observations.Add(new MarketObservation
            {
                Source = Source, Symbol = symbol, Unit = quote.Currency,
                Value = quote.RegularMarketPrice, ObservedAt = quote.RegularMarketTime.Value.ToUniversalTime(),
                FetchedAt = clock.GetUtcNow(), Volume = quote.RegularMarketVolume,
                Name = MarketMetadata.Name(quote.LongName, quote.ShortName),
                Category = MarketMetadata.Category(configuration["Market:BrapiClasses"], symbol, quote.QuoteType),
                LogoUrl = MarketMetadata.Logo(quote.Logourl),
                MarketCap = MarketMetadata.Amount(quote.MarketCap),
            });
        }

        return observations;
    }

    private int ReadInt(string key, int fallback, int min, int max) =>
        int.TryParse(configuration[key], out var parsed) ? Math.Clamp(parsed, min, max) : fallback;

    private record BrapiResponse(BrapiQuote[] Results);
    private record BrapiQuote(string Symbol, string Currency, decimal RegularMarketPrice,
        DateTimeOffset? RegularMarketTime, decimal? RegularMarketVolume, string? LongName,
        string? ShortName, string? QuoteType, string? Logourl, decimal? MarketCap);
}
