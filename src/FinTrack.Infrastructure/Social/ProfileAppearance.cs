using System.Text.RegularExpressions;

namespace FinTrack.Infrastructure.Social;

public static partial class ProfileAppearance
{
    public const string Photo = "photo";
    public const string DefaultPalette = "mata";
    public const string DefaultCover = "horizonte";
    public const string UploadedCover = "upload";

    private static readonly HashSet<string> Avatars =
    [
        Photo, "initials", "grao", "mare", "farol", "capivara", "cometa", "mandacaru",
        "panda", "panda-vermelho", "raposa", "canguru", "arara", "lontra"
    ];
    private static readonly HashSet<string> Palettes = [DefaultPalette, "marinho", "terracota", "ameixa", "dourado"];
    private static readonly HashSet<string> Covers = [DefaultCover, "atlas", "orbita", "liso", "aurora", "mosaico", "relevo", "sol", UploadedCover];

    public static bool IsValid(string? avatar, string? palette, string? cover) =>
        (avatar is null || Avatars.Contains(avatar))
        && (palette is null || Palettes.Contains(palette))
        && (cover is null || Covers.Contains(cover));

    // Null means that an older client did not submit this field; empty restores the palette color.
    public static bool IsValidColor(string? color) => string.IsNullOrEmpty(color) || ColorPattern().IsMatch(color);

    [GeneratedRegex(@"\A#[0-9A-Fa-f]{6}\z", RegexOptions.CultureInvariant)]
    private static partial Regex ColorPattern();
}
