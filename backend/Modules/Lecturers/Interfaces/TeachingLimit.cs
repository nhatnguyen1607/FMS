namespace Fms.Lecturers.Interfaces;

public static class TeachingLimit
{
    // Document 04, UC-01 E2.
    private const decimal OverloadShare = 1.5m;

    public static bool Exceeded(decimal? hours, decimal? quota) => hours > quota * OverloadShare;
}
