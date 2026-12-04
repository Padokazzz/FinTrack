using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using FinTrack.Application.Interfaces.Services;
using FinTrack.Infrastructure.Social;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinTrack.Api.Controllers;

[ApiController]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/profiles")]
public sealed partial class ProfilesController(ProfileService profiles, ICurrentUserService currentUser) : ControllerBase
{
    [HttpGet("me")]
    public async Task<IActionResult> Own(CancellationToken ct) =>
        Ok(await profiles.GetOwnAsync(currentUser.UserId, ct));

    [HttpGet("me/identity")]
    public async Task<IActionResult> Identity(CancellationToken ct) =>
        Ok(await profiles.GetIdentityAsync(currentUser.UserId, ct));

    [HttpGet("me/view")]
    public async Task<IActionResult> OwnView(CancellationToken ct) =>
        Ok(await profiles.GetOwnViewAsync(currentUser.UserId, ct));

    [HttpGet("me/badges")]
    public Task<BadgeChoice[]> EarnedBadges(CancellationToken ct) =>
        profiles.GetEarnedBadgesAsync(currentUser.UserId, ct);

    [HttpPut("me")]
    [RequestSizeLimit(900_000)]
    public async Task<IActionResult> Save(SaveProfile request, CancellationToken ct)
    {
        var username = NormalizeUsername(request.Username);
        var name = request.DisplayName.Trim();
        if (!UsernamePattern().IsMatch(username) || username is "fintrack" or "admin" or "suporte")
            return BadRequest(new { message = "Use de 3 a 24 caracteres: letras, números ou sublinhado. Comece com uma letra ou número." });
        if (name.Length == 0)
            return BadRequest(new { message = "Informe o nome que será exibido no perfil." });

        if (!ProfileAppearance.IsValid(request.AvatarStyle, request.Palette, request.Cover))
            return BadRequest(new { message = "Escolha um avatar, uma paleta e uma capa disponíveis no editor." });

        if (!ProfileIdentity.AreValid(request.Interests))
            return BadRequest(new { message = "Escolha até cinco interesses diferentes da lista." });
        if (request.PinnedBadgeId is { Length: > 0 } badgeId && !await profiles.OwnsBadgeAsync(currentUser.UserId, badgeId, ct))
            return BadRequest(new { message = "Escolha um emblema que você já conquistou." });

        if (!ProfileAppearance.IsValidColor(request.PageColor) || !ProfileAppearance.IsValidColor(request.AccentColor))
            return BadRequest(new { message = "Escolha cores válidas para o fundo e o destaque do perfil." });
        if (!ProfileHighlights.TryNormalize(request.Highlights, out var highlightsJson))
            return BadRequest(new { message = "Fixe até três links HTTPS diferentes, cada um com um título de até 60 caracteres." });

        var cover = request.CoverPixels is null ? null : AvatarImage.EncodeCover(request.CoverPixels);
        if ((request.CoverPixels is not null && (cover is null || request.RemoveCoverPhoto))
            || (request.RemoveCoverPhoto && request.Cover == ProfileAppearance.UploadedCover))
            return BadRequest(new { message = "Não foi possível salvar a imagem de capa escolhida." });

        var contactUrl = request.ContactUrl?.Trim();
        if (!string.IsNullOrEmpty(contactUrl))
        {
            if (!ProfileHighlights.TryHttpsUrl(contactUrl, out var destination))
                return BadRequest(new { message = "O link de contato deve usar HTTPS e ter um endereço válido." });
            contactUrl = destination.AbsoluteUri;
        }

        var png = request.PhotoPixels is null ? null : AvatarImage.Encode(request.PhotoPixels);
        if (request.PhotoPixels is not null && (png is null || request.RemovePhoto))
            return BadRequest(new { message = "Não foi possível salvar a foto selecionada." });

        var saved = await profiles.SaveAsync(currentUser.UserId,
            new ProfileSettings(username, name, request.Bio?.Trim() ?? "", request.Visible, request.ShowBadges,
                request.AvatarStyle, request.Palette, request.Cover, png, request.RemovePhoto,
                request.Tagline?.Trim(), request.Interests, request.PinnedBadgeId,
                cover, request.RemoveCoverPhoto, request.PageColor, request.AccentColor, highlightsJson, contactUrl), ct);
        if (!saved)
            return Conflict(new { message = "Esse nome de usuário já está em uso." });
        return NoContent();
    }

    [HttpPut("me/photo")]
    [RequestSizeLimit(210_000)]
    public async Task<IActionResult> Upload(PhotoUpload request, CancellationToken ct)
    {
        var png = AvatarImage.Encode(request.Pixels);
        if (png is null)
            return BadRequest(new { message = "Não foi possível ler a foto. Selecione outra imagem." });
        return await profiles.SetPhotoAsync(currentUser.UserId, png, ct) ? NoContent() : NotFound();
    }

    [HttpDelete("me/photo")]
    public async Task<IActionResult> RemovePhoto(CancellationToken ct) =>
        await profiles.SetPhotoAsync(currentUser.UserId, null, ct) ? NoContent() : NotFound();

    [HttpGet("directory")]
    public async Task<IActionResult> Directory([FromQuery, MaxLength(64)] string? query,
        [FromQuery, MaxLength(24)] string? after, CancellationToken ct, [FromQuery] bool following = false)
    {
        var text = (query ?? "").Trim();
        var prefix = text.TrimStart('@').ToLowerInvariant();
        var items = await profiles.SearchAsync(currentUser.UserId, prefix, NormalizeUsername(after ?? ""), text.StartsWith('@'), following, ct);
        return Ok(new { items = items.Take(20), next = items.Length > 20 ? items[19].Username : null });
    }

    [HttpGet("people/{username}")]
    public async Task<IActionResult> Person([MaxLength(24)] string username, CancellationToken ct)
    {
        var profile = await profiles.GetCommunityAsync(currentUser.UserId, NormalizeUsername(username), ct);
        return profile is null ? NotFound() : Ok(profile);
    }

    [HttpPut("people/{username}/applause")]
    public Task<IActionResult> Applaud([MaxLength(24)] string username, CancellationToken ct) => Applause(username, true, ct);

    [HttpDelete("people/{username}/applause")]
    public Task<IActionResult> Withdraw([MaxLength(24)] string username, CancellationToken ct) => Applause(username, false, ct);

    private async Task<IActionResult> Applause(string username, bool active, CancellationToken ct) =>
        await profiles.ApplaudAsync(currentUser.UserId, NormalizeUsername(username), active, ct) ? NoContent() : NotFound();

    [HttpPut("people/{username}/follow")]
    public Task<IActionResult> Follow([MaxLength(24)] string username, CancellationToken ct) => ChangeFollow(username, true, ct);

    [HttpDelete("people/{username}/follow")]
    public Task<IActionResult> Unfollow([MaxLength(24)] string username, CancellationToken ct) => ChangeFollow(username, false, ct);

    private async Task<IActionResult> ChangeFollow(string username, bool active, CancellationToken ct) =>
        await profiles.FollowAsync(currentUser.UserId, NormalizeUsername(username), active, ct) ? NoContent() : NotFound();

    private static string NormalizeUsername(string value) => value.Trim().ToLowerInvariant();

    [GeneratedRegex(@"\A[a-z0-9][a-z0-9_]{2,23}\z", RegexOptions.CultureInvariant)]
    private static partial Regex UsernamePattern();
}

public sealed record SaveProfile([Required, MaxLength(24)] string Username, [Required, MaxLength(64)] string DisplayName,
    [MaxLength(280)] string? Bio, bool Visible = false, bool ShowBadges = false,
    [MaxLength(16)] string? AvatarStyle = null, [MaxLength(16)] string? Palette = null, [MaxLength(16)] string? Cover = null,
    [MaxLength(AvatarImage.Base64Length)] string? PhotoPixels = null, bool RemovePhoto = false,
    [MaxLength(72)] string? Tagline = null, [MaxLength(ProfileIdentity.MaxInterests)] string[]? Interests = null,
    [MaxLength(32)] string? PinnedBadgeId = null,
    [MaxLength(AvatarImage.CoverBase64Length)] string? CoverPixels = null, bool RemoveCoverPhoto = false,
    [MaxLength(7)] string? PageColor = null, [MaxLength(7)] string? AccentColor = null,
    [MaxLength(ProfileHighlights.Capacity)] HighlightInput[]? Highlights = null,
    [MaxLength(512)] string? ContactUrl = null);

public sealed record PhotoUpload([Required, MaxLength(AvatarImage.Base64Length)] string Pixels);
