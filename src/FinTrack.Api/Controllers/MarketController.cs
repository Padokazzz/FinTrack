using System.ComponentModel.DataAnnotations;
using FinTrack.Infrastructure.Market;
using FinTrack.Application.Interfaces.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinTrack.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/market")]
public class MarketController(MarketStore market, MarketCatalog catalog, MarketFavorites favorites, ICurrentUserService user) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<MarketQuote>>> List([FromQuery, MaxLength(24)] string? search,
        [FromQuery] int? days, CancellationToken ct)
    {
        if (days is not (null or 1 or 7 or 30 or 90 or 365))
            return BadRequest(new { message = "Período de histórico inválido." });
        return Ok(await market.OverviewAsync(search, ct, days));
    }

    [AllowAnonymous]
    [HttpGet("public-quotes")]
    public Task<IReadOnlyList<MarketQuote>> PublicQuotes([FromQuery, MaxLength(24)] string? search, CancellationToken ct) =>
        market.ListAsync(search, ct);

    [AllowAnonymous]
    [HttpGet("comparison-history")]
    public async Task<ActionResult<IReadOnlyList<MarketPricePoint>>> ComparisonHistory(
        [FromQuery, Required, MaxLength(16)] string source,
        [FromQuery, Required, MaxLength(24)] string symbol, CancellationToken ct,
        [FromQuery, MaxLength(100)] string? providerId)
    {
        if (source is not ("brapi" or "CoinCap"))
            return BadRequest(new { message = "Fonte de cotação inválida." });

        return Ok(await market.ComparisonHistoryAsync(source, symbol.ToUpperInvariant(), ct, providerId));
    }

    [HttpGet("favorites")]
    public Task<IReadOnlyList<MarketFavorites.Favorite>> Favorites(CancellationToken ct) => favorites.ListAsync(user.UserId, ct);

    [HttpPut("favorites")]
    public async Task<IActionResult> AddFavorite([FromQuery, Required, MaxLength(16)] string source,
        [FromQuery, Required, MaxLength(24)] string symbol, CancellationToken ct) =>
        await favorites.AddAsync(user.UserId, source, symbol.ToUpperInvariant(), ct) ? NoContent() : NotFound();

    [HttpDelete("favorites")]
    public async Task<IActionResult> RemoveFavorite([FromQuery, Required, MaxLength(16)] string source,
        [FromQuery, Required, MaxLength(24)] string symbol, CancellationToken ct)
    {
        await favorites.RemoveAsync(user.UserId, source, symbol.ToUpperInvariant(), ct);
        return NoContent();
    }

    [HttpGet("series")]
    public async Task<ActionResult<MarketSeries>> Series([FromQuery, Required, MaxLength(16)] string source,
        [FromQuery, Required, MaxLength(24)] string symbol, [FromQuery] int? days,
        [FromQuery, MaxLength(100)] string? providerId, CancellationToken ct, [FromQuery] bool includeWindows = false)
    {
        if (days is not (null or 1 or 7 or 30 or 90 or 365))
            return BadRequest(new { message = "Período de histórico inválido." });

        return Ok(await market.SeriesAsync(source, symbol.ToUpperInvariant(), days, ct, providerId, includeWindows));
    }

    [AllowAnonymous]
    [HttpGet("catalog")]
    public Task<MarketCatalogPage> Catalog([FromQuery, MaxLength(16)] string? source,
        [FromQuery, MaxLength(80)] string? search, CancellationToken ct,
        [FromQuery, Range(1, 10000)] int page = 1, [FromQuery, Range(1, 100)] int size = 30) =>
        catalog.ReadAsync(source, search, page, size, ct);

    [HttpGet("history")]
    public Task<IReadOnlyList<MarketQuote>> History([FromQuery, Required, MaxLength(16)] string source,
        [FromQuery, Required, MaxLength(24)] string symbol, CancellationToken ct) =>
        market.HistoryAsync(source, symbol.ToUpperInvariant(), ct);
}
