namespace FinTrack.Domain.Entities;

public sealed class SocialProfile
{
    public Guid UserId { get; set; }
    public string Username { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Bio { get; set; } = "";
    public string Tagline { get; set; } = "";
    public string[] Interests { get; set; } = [];
    public string? ContactUrl { get; set; }
    public string? PinnedBadgeId { get; set; }
    public bool Visible { get; set; }
    public bool ShowBadges { get; set; }
    public string AvatarStyle { get; set; } = "photo";
    public string Palette { get; set; } = "mata";
    public string Cover { get; set; } = "horizonte";
    public byte[]? CoverPng { get; set; }
    public string? PageColor { get; set; }
    public string? AccentColor { get; set; }
    public string HighlightsJson { get; set; } = "[]";
    public byte[]? AvatarPng { get; set; }
}

public sealed class ProfileApplause
{
    public Guid SenderId { get; set; }
    public Guid RecipientId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class ProfileFollow
{
    public Guid FollowerId { get; set; }
    public Guid FollowedId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
