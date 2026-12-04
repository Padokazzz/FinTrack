namespace FinTrack.Infrastructure.Gamification;

public sealed record ExperienceProgress(long Xp)
{
    public const int PointsPerLevel = 100;
    public long Level => LevelFor(Xp);

    public static long LevelFor(long xp) => xp / PointsPerLevel + 1;
}
