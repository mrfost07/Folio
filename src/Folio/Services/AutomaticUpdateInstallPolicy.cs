namespace Folio.Services;

/// <summary>
/// When a downloaded update may announce itself and install. Installing closes
/// the widgets for a moment, so it never cuts off something Folio is doing and
/// never appears over a full-screen app.
/// </summary>
internal static class AutomaticUpdateInstallPolicy
{
    /// <summary>Time to read the notice, or to choose Later, before Folio restarts.</summary>
    internal static readonly TimeSpan NoticeDuration = TimeSpan.FromSeconds(20);

    /// <summary>How long Later, or a try that did not start, puts the update off.</summary>
    internal static readonly TimeSpan PostponeDuration = TimeSpan.FromHours(1);

    /// <summary>
    /// A version that keeps failing is left to the person, who can start it
    /// from Settings and see what is wrong.
    /// </summary>
    internal const int MaximumAttempts = 3;

    public static bool ShouldInstall(
        MemoryCleanupActivitySnapshot activity,
        bool isFullscreenAppActive,
        bool isTransferringFiles) =>
        !isFullscreenAppActive &&
        !isTransferringFiles &&
        !activity.IsWidgetInteractionActive &&
        !activity.IsSettingsOpen &&
        !activity.IsOnboardingOpen &&
        !activity.IsSearchPopupVisible &&
        !activity.IsDesktopOrganizationOpen;
}
