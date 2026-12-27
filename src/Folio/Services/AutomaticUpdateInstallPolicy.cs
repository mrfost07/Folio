namespace Folio.Services;

/// <summary>
/// When a downloaded update may install without a click. Installing closes the
/// widgets for a moment, so it waits until nobody is there to be interrupted
/// and nothing Folio is doing would be cut off.
/// </summary>
internal static class AutomaticUpdateInstallPolicy
{
    internal const uint UserAwayMilliseconds = 5 * 60_000;

    /// <summary>
    /// A version that keeps failing is left to the person, who can start it
    /// from Settings and see what is wrong.
    /// </summary>
    internal const int MaximumAttempts = 3;

    public static bool ShouldInstall(
        MemoryCleanupActivitySnapshot activity,
        uint millisecondsSinceLastInput,
        bool isFullscreenAppActive,
        bool isTransferringFiles) =>
        millisecondsSinceLastInput >= UserAwayMilliseconds &&
        !isFullscreenAppActive &&
        !isTransferringFiles &&
        !activity.IsWidgetInteractionActive &&
        !activity.IsSettingsOpen &&
        !activity.IsOnboardingOpen &&
        !activity.IsSearchPopupVisible &&
        !activity.IsDesktopOrganizationOpen;
}
