using FinTrack.Domain.Entities;
using FinTrack.Infrastructure.Data;
using FinTrack.Infrastructure.Gamification;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Infrastructure.Social;

public sealed record ProfileSettings(string Username, string DisplayName, string Bio, bool Visible, bool ShowBadges,
    string? AvatarStyle, string? Palette, string? Cover, byte[]? AvatarPng, bool RemovePhoto,
    string? Tagline, string[]? Interests, string? PinnedBadgeId,
    byte[]? CoverPng, bool RemoveCoverPhoto, string? PageColor, string? AccentColor, string? HighlightsJson, string? ContactUrl);
public sealed record PersonalProfile(string Username, string DisplayName, string Bio, bool Visible, bool ShowBadges, string? Photo,
    string AvatarStyle, string Palette, string Cover, string Tagline, string[] Interests, string? PinnedBadgeId,
    string? CoverPhoto, string? PageColor, string? AccentColor, ProfileHighlight[] Highlights, string? ContactUrl, ExperienceProgress Progress);
public sealed record ProfileIdentitySummary(string DisplayName, string AvatarStyle, string? Photo);
public sealed record PersonalProfileView(CommunityProfile Profile, bool Visible);
public sealed record PublicProfileCard(string Username, string DisplayName, string AvatarStyle, string Tagline, bool HasContact);
public sealed record PublicBadge(string Title, string Track);
public sealed record BadgeChoice(string Id, string Title, string Track);
public sealed record CommunityProfile(string Username, string DisplayName, string Bio, string? Photo,
    string AvatarStyle, string Palette, string Cover, string Tagline, string[] Interests, PublicBadge? PinnedBadge,
    string? CoverPhoto, string? PageColor, string? AccentColor, ProfileHighlight[] Highlights, string? ContactUrl,
    bool ShowsBadges, IReadOnlyList<PublicBadge> Badges, int Applause, bool Applauded, bool CanApplaud, bool OwnProfile, ExperienceProgress? Progress,
    int Followers, int Following, bool Followed, bool CanFollow);

public sealed class ProfileService(FinTrackDbContext db, TimeProvider clock)
{
    // Only definitions already earned in the XP ledger are projected to a social profile.
    private static readonly IReadOnlyDictionary<string, PublicBadge> PublicBadges = BadgeCatalog.For(
        new BadgeProgress(Enum.GetValues<BadgeMetric>().ToDictionary(metric => metric, _ => long.MaxValue)))
        .ToDictionary(badge => badge.Id, badge => new PublicBadge(badge.Title, badge.Track));

    public async Task<PersonalProfile?> GetOwnAsync(Guid userId, CancellationToken ct)
    {
        var profile = await db.SocialProfiles.AsNoTracking().SingleOrDefaultAsync(item => item.UserId == userId, ct);
        return profile is null ? null : new(profile.Username, profile.DisplayName, profile.Bio, profile.Visible,
            profile.ShowBadges, Photo(profile.AvatarPng), profile.AvatarStyle, profile.Palette, profile.Cover,
            profile.Tagline, profile.Interests, profile.PinnedBadgeId,
            Photo(profile.CoverPng), profile.PageColor, profile.AccentColor, ProfileHighlights.Read(profile.HighlightsJson), profile.ContactUrl,
            await GetProgressAsync(userId, ct));
    }

    public async Task<ProfileIdentitySummary?> GetIdentityAsync(Guid userId, CancellationToken ct)
    {
        var own = await db.SocialProfiles.AsNoTracking().Where(item => item.UserId == userId)
            .Select(item => new
            {
                item.DisplayName, item.AvatarStyle,
                Photo = item.AvatarStyle == ProfileAppearance.Photo ? item.AvatarPng : null
            }).SingleOrDefaultAsync(ct);
        return own is null ? null : new(own.DisplayName, own.AvatarStyle, Photo(own.Photo));
    }

    public Task<PersonalProfileView?> GetOwnViewAsync(Guid userId, CancellationToken ct) =>
        GetViewAsync(userId, db.SocialProfiles.AsNoTracking().Where(item => item.UserId == userId), ct);

    private async Task<ExperienceProgress> GetProgressAsync(Guid userId, CancellationToken ct) =>
        new(await db.ExperienceEvents.Where(item => item.UserId == userId && item.Points > 0)
            .SumAsync(item => (long)item.Points, ct));

    private Task<string[]> GetEarnedBadgeIdsAsync(Guid userId, CancellationToken ct) =>
        db.ExperienceEvents.AsNoTracking().Where(item => item.UserId == userId && item.Key.StartsWith("badge:"))
            .OrderByDescending(item => item.OccurredAt).ThenBy(item => item.Key).Select(item => item.Activity).ToArrayAsync(ct);

    public async Task<BadgeChoice[]> GetEarnedBadgesAsync(Guid userId, CancellationToken ct)
    {
        var ids = await GetEarnedBadgeIdsAsync(userId, ct);
        return ids.Where(PublicBadges.ContainsKey).Select(id => new BadgeChoice(id, PublicBadges[id].Title, PublicBadges[id].Track)).ToArray();
    }

    public Task<bool> OwnsBadgeAsync(Guid userId, string id, CancellationToken ct) =>
        PublicBadges.ContainsKey(id)
            ? db.ExperienceEvents.AnyAsync(item => item.UserId == userId && item.Key == "badge:" + id && item.Activity == id, ct)
            : Task.FromResult(false);

    public async Task<bool> SaveAsync(Guid userId, ProfileSettings settings, CancellationToken ct)
    {
        // The unique username index arbitrates simultaneous claims. The profile and any photo change are saved in the same statement.
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "SocialProfiles" ("UserId", "Username", "DisplayName", "Bio", "Visible", "ShowBadges", "AvatarStyle", "Palette", "Cover", "AvatarPng", "Tagline", "Interests", "PinnedBadgeId",
                    "CoverPng", "PageColor", "AccentColor", "HighlightsJson", "ContactUrl")
                VALUES ({userId}, {settings.Username}, {settings.DisplayName}, {settings.Bio}, {settings.Visible}, {settings.ShowBadges},
                    COALESCE({settings.AvatarStyle}, {ProfileAppearance.Photo}), COALESCE({settings.Palette}, {ProfileAppearance.DefaultPalette}),
                    COALESCE({settings.Cover}, {ProfileAppearance.DefaultCover}), {settings.AvatarPng},
                    COALESCE({settings.Tagline}, ''), COALESCE({settings.Interests}, ARRAY[]::text[]), NULLIF({settings.PinnedBadgeId}::text, ''),
                    {settings.CoverPng}, NULLIF({settings.PageColor}::text, ''), NULLIF({settings.AccentColor}::text, ''),
                    COALESCE({settings.HighlightsJson}::jsonb, '[]'::jsonb), NULLIF({settings.ContactUrl}::text, ''))
                ON CONFLICT ("UserId") DO UPDATE SET "Username" = EXCLUDED."Username", "DisplayName" = EXCLUDED."DisplayName",
                    "Bio" = EXCLUDED."Bio", "Visible" = EXCLUDED."Visible", "ShowBadges" = EXCLUDED."ShowBadges",
                    "AvatarStyle" = COALESCE({settings.AvatarStyle}, "SocialProfiles"."AvatarStyle"),
                    "Palette" = COALESCE({settings.Palette}, "SocialProfiles"."Palette"),
                    "Cover" = COALESCE({settings.Cover}, "SocialProfiles"."Cover"),
                    "Tagline" = COALESCE({settings.Tagline}, "SocialProfiles"."Tagline"),
                    "Interests" = COALESCE({settings.Interests}, "SocialProfiles"."Interests"),
                    "PinnedBadgeId" = CASE WHEN {settings.PinnedBadgeId}::text IS NULL THEN "SocialProfiles"."PinnedBadgeId"
                        ELSE EXCLUDED."PinnedBadgeId" END,
                    "CoverPng" = CASE WHEN {settings.RemoveCoverPhoto} THEN NULL
                        ELSE COALESCE(EXCLUDED."CoverPng", "SocialProfiles"."CoverPng") END,
                    "PageColor" = CASE WHEN {settings.PageColor}::text IS NULL THEN "SocialProfiles"."PageColor" ELSE EXCLUDED."PageColor" END,
                    "AccentColor" = CASE WHEN {settings.AccentColor}::text IS NULL THEN "SocialProfiles"."AccentColor" ELSE EXCLUDED."AccentColor" END,
                    "HighlightsJson" = COALESCE({settings.HighlightsJson}::jsonb, "SocialProfiles"."HighlightsJson"),
                    "ContactUrl" = CASE WHEN {settings.ContactUrl}::text IS NULL THEN "SocialProfiles"."ContactUrl"
                        ELSE EXCLUDED."ContactUrl" END,
                    "AvatarPng" = CASE WHEN {settings.RemovePhoto} THEN NULL
                        ELSE COALESCE(EXCLUDED."AvatarPng", "SocialProfiles"."AvatarPng") END
                """, ct);
            return true;
        }
        catch (Npgsql.PostgresException error) when (error.SqlState == Npgsql.PostgresErrorCodes.UniqueViolation
            && error.ConstraintName == "IX_SocialProfiles_Username")
        {
            return false;
        }
    }

    public async Task<bool> SetPhotoAsync(Guid userId, byte[]? png, CancellationToken ct)
    {
        var own = db.SocialProfiles.Where(item => item.UserId == userId);
        if (png is null)
            return await own.ExecuteUpdateAsync(set => set.SetProperty(item => item.AvatarPng, (byte[]?)null), ct) > 0;
        return await own.ExecuteUpdateAsync(set => set.SetProperty(item => item.AvatarPng, png)
            .SetProperty(item => item.AvatarStyle, ProfileAppearance.Photo), ct) > 0;
    }

    public Task<PublicProfileCard[]> SearchAsync(Guid userId, string query, string cursor, bool onlyHandle, bool following, CancellationToken ct)
    {
        var found = db.SocialProfiles.AsNoTracking().Where(item => item.Visible && item.UserId != userId);
        if (following)
            found = found.Where(item => db.ProfileFollows.Any(follow => follow.FollowerId == userId && follow.FollowedId == item.UserId)
                && db.SocialProfiles.Any(viewer => viewer.UserId == userId && viewer.Visible));
        if (query.Length > 0)
        {
            var escaped = query.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
            found = found.Where(item => item.Username.StartsWith(query)
                || !onlyHandle && EF.Functions.ILike(item.DisplayName, $"%{escaped}%", "\\"));
        }
        if (cursor.Length > 0)
            found = found.Where(item => item.Username.CompareTo(cursor) > 0);
        return found.OrderBy(item => item.Username).Take(21)
            .Select(item => new PublicProfileCard(item.Username, item.DisplayName, item.AvatarStyle, item.Tagline, item.ContactUrl != null)).ToArrayAsync(ct);
    }

    public async Task<CommunityProfile?> GetCommunityAsync(Guid viewerId, string username, CancellationToken ct)
    {
        var view = await GetViewAsync(viewerId, db.SocialProfiles.AsNoTracking()
            .Where(item => item.Username == username && (item.Visible || item.UserId == viewerId)), ct);
        return view?.Profile;
    }

    private async Task<PersonalProfileView?> GetViewAsync(Guid viewerId, IQueryable<SocialProfile> profiles, CancellationToken ct)
    {
        var result = await profiles.Select(item => new
            {
                item.Username, item.DisplayName, item.Bio, item.ShowBadges, item.Visible, item.UserId, item.AvatarStyle, item.Palette, item.Cover,
                item.Tagline, item.Interests, item.PinnedBadgeId,
                item.PageColor, item.AccentColor, item.HighlightsJson, item.ContactUrl,
                CoverPng = item.Cover == ProfileAppearance.UploadedCover ? item.CoverPng : null,
                AvatarPng = item.AvatarStyle == ProfileAppearance.Photo ? item.AvatarPng : null,
                applausable = db.SocialProfiles.Any(viewer => viewer.UserId == viewerId && viewer.Visible),
                applause = db.ProfileApplause.Count(reaction => reaction.RecipientId == item.UserId
                    && db.SocialProfiles.Any(sender => sender.UserId == reaction.SenderId && sender.Visible)),
                applauded = db.ProfileApplause.Any(reaction => reaction.RecipientId == item.UserId && reaction.SenderId == viewerId),
                followers = db.ProfileFollows.Count(follow => follow.FollowedId == item.UserId
                    && db.SocialProfiles.Any(follower => follower.UserId == follow.FollowerId && follower.Visible)),
                following = db.ProfileFollows.Count(follow => follow.FollowerId == item.UserId
                    && db.SocialProfiles.Any(target => target.UserId == follow.FollowedId && target.Visible)),
                followed = db.ProfileFollows.Any(follow => follow.FollowerId == viewerId && follow.FollowedId == item.UserId)
            }).SingleOrDefaultAsync(ct);
        if (result is null)
            return null;

        IReadOnlyList<PublicBadge> badges = [];
        PublicBadge? pinnedBadge = null;
        if (result.ShowBadges)
        {
            var ids = await GetEarnedBadgeIdsAsync(result.UserId, ct);
            badges = ids.Where(PublicBadges.ContainsKey).Select(id => PublicBadges[id]).ToArray();
            if (result.PinnedBadgeId is { } selection && ids.Contains(selection))
                pinnedBadge = PublicBadges.GetValueOrDefault(selection);
        }

        var ownProfile = viewerId == result.UserId;
        var progress = ownProfile || result.ShowBadges ? await GetProgressAsync(result.UserId, ct) : null;
        var canFollow = result.applausable && result.Visible && !ownProfile;
        var profile = new CommunityProfile(result.Username, result.DisplayName, result.Bio, Photo(result.AvatarPng), result.AvatarStyle, result.Palette,
            result.Cover, result.Tagline, result.Interests, pinnedBadge,
            Photo(result.CoverPng), result.PageColor, result.AccentColor, ProfileHighlights.Read(result.HighlightsJson), result.ContactUrl, result.ShowBadges,
            badges, result.applause, result.applauded && result.applausable,
            result.applausable && !ownProfile, ownProfile, progress,
            result.followers, result.following, canFollow && result.followed, canFollow);
        return new(profile, result.Visible);
    }

    public async Task<bool> ApplaudAsync(Guid senderId, string username, bool active, CancellationToken ct)
    {
        var target = await db.SocialProfiles.AsNoTracking().Where(item => item.Visible && item.Username == username
                && item.UserId != senderId)
            .Select(item => (Guid?)item.UserId).SingleOrDefaultAsync(ct);
        if (target is not { } recipientId)
            return false;

        if (!active)
        {
            await db.ProfileApplause.Where(item => item.SenderId == senderId && item.RecipientId == recipientId)
                .ExecuteDeleteAsync(ct);
            return true;
        }
        var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "ProfileApplause" ("SenderId", "RecipientId", "CreatedAt")
            SELECT sender."UserId", recipient."UserId", {clock.GetUtcNow()}
            FROM "SocialProfiles" sender CROSS JOIN "SocialProfiles" recipient
            WHERE sender."UserId" = {senderId} AND recipient."UserId" = {recipientId}
                AND sender."Visible" AND recipient."Visible"
            ON CONFLICT ("SenderId", "RecipientId") DO NOTHING
            """, ct);
        return changed == 1 || await db.ProfileApplause.AnyAsync(
            item => item.SenderId == senderId && item.RecipientId == recipientId
                && db.SocialProfiles.Any(sender => sender.UserId == senderId && sender.Visible)
                && db.SocialProfiles.Any(recipient => recipient.UserId == recipientId && recipient.Visible), ct);
    }

    public async Task<bool> FollowAsync(Guid followerId, string username, bool active, CancellationToken ct)
    {
        var target = await db.SocialProfiles.Where(item => item.Visible && item.Username == username && item.UserId != followerId)
            .Select(item => (Guid?)item.UserId).SingleOrDefaultAsync(ct);
        if (target is not { } followedId)
            return false;

        var relation = db.ProfileFollows.Where(item => item.FollowerId == followerId && item.FollowedId == followedId);
        if (!active)
        {
            await relation.ExecuteDeleteAsync(ct);
            return true;
        }

        var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "ProfileFollows" ("FollowerId", "FollowedId", "CreatedAt")
            SELECT follower."UserId", target."UserId", {clock.GetUtcNow()}
            FROM "SocialProfiles" follower CROSS JOIN "SocialProfiles" target
            WHERE follower."UserId" = {followerId} AND target."UserId" = {followedId}
                AND follower."Visible" AND target."Visible"
            ON CONFLICT ("FollowerId", "FollowedId") DO NOTHING
            """, ct);
        return changed == 1 || await relation.AnyAsync(item =>
            db.SocialProfiles.Any(follower => follower.UserId == item.FollowerId && follower.Visible)
            && db.SocialProfiles.Any(followed => followed.UserId == item.FollowedId && followed.Visible), ct);
    }

    private static string? Photo(byte[]? bytes) => bytes is null ? null : Convert.ToBase64String(bytes);
}
