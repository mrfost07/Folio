namespace Folio.Services;

internal enum WhatsNewPicture
{
    Updates,
    ItemsInPlace,
    DesktopIcons
}

/// <summary>One page of the What's new screen, with an optional Settings page to open.</summary>
internal sealed record WhatsNewStep(
    WhatsNewPicture Picture,
    string TitleKey,
    string BodyKey,
    string? SettingsSection = null,
    string? SettingsTextKey = null);

/// <summary>
/// What the What's new screen shows. It describes one release only: replace the
/// steps and the version together with every new version.
/// </summary>
internal static class WhatsNewContent
{
    internal const string Version = "1.6.2";

    internal static IReadOnlyList<WhatsNewStep> Steps { get; } =
    [
        new(WhatsNewPicture.Updates, "WhatsNew.Updates.Title", "WhatsNew.Updates.Body", "About", "WhatsNew.Updates.Settings"),
        new(WhatsNewPicture.ItemsInPlace, "WhatsNew.ItemsInPlace.Title", "WhatsNew.ItemsInPlace.Body", "AppearanceDetail", "WhatsNew.ItemsInPlace.Settings"),
        new(WhatsNewPicture.DesktopIcons, "WhatsNew.DesktopIcons.Title", "WhatsNew.DesktopIcons.Body")
    ];

    /// <summary>
    /// A build whose steps were not replaced shows its release notes instead of
    /// the news of an older version.
    /// </summary>
    internal static bool Describes(string? version) =>
        string.Equals(version?.Trim(), Version, StringComparison.Ordinal);
}
