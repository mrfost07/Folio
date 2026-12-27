namespace Folio.Services;

/// <summary>
/// Pacing for the background update check and its downloads. The feed is a
/// static file under 1 KB that GitHub's servers keep for ten minutes, so
/// asking more often would only return the same copy.
/// </summary>
public static class BackgroundUpdateCheckPolicy
{
    public static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(10);

    /// <summary>
    /// How often a routine check stores its time on disk. The time in memory
    /// is always current.
    /// </summary>
    public static readonly TimeSpan SaveInterval = TimeSpan.FromHours(6);

    /// <summary>
    /// Wait before downloading a version again after it failed: 20 minutes,
    /// 40, and so on up to about 5 hours. Without it, a broken release would
    /// download its installer again at every check.
    /// </summary>
    public static TimeSpan GetDownloadRetryDelay(int failures) =>
        CheckInterval * (1 << Math.Clamp(failures, 1, 5));
}
