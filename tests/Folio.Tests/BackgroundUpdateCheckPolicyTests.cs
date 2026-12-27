using Folio.Models;
using Folio.Services;

namespace Folio.Tests;

/// <summary>
/// Pacing of the update check. A new release should reach people within
/// minutes, while a broken one must not download its installer again and again.
/// </summary>
public sealed class BackgroundUpdateCheckPolicyTests
{
    [Fact]
    public void NewReleases_AreNoticedWithinMinutes()
    {
        Assert.InRange(
            BackgroundUpdateCheckPolicy.CheckInterval,
            TimeSpan.FromMinutes(5),
            TimeSpan.FromMinutes(15));
    }

    [Theory]
    [InlineData(1, 20)]
    [InlineData(2, 40)]
    [InlineData(3, 80)]
    [InlineData(5, 320)]
    [InlineData(50, 320)]
    public void FailedDownloads_AreRetriedLessAndLess(int failures, int expectedMinutes)
    {
        Assert.Equal(
            TimeSpan.FromMinutes(expectedMinutes),
            BackgroundUpdateCheckPolicy.GetDownloadRetryDelay(failures));
    }
}

/// <summary>
/// Installing closes Folio, so every reason to wait has to hold it back.
/// </summary>
public sealed class AutomaticUpdateInstallPolicyTests
{
    private const uint Away = AutomaticUpdateInstallPolicy.UserAwayMilliseconds;

    [Fact]
    public void InstallsOnceNobodyIsUsingThePc()
    {
        // Widgets on screen and a pointer left on one do not count as use.
        var activity = new MemoryCleanupActivitySnapshot(
            HasVisibleWidgets: true, false, false, false, false,
            IsFolioForeground: true, IsPointerOverFolio: true);

        Assert.True(AutomaticUpdateInstallPolicy.ShouldInstall(activity, Away, false, false));
        Assert.False(AutomaticUpdateInstallPolicy.ShouldInstall(activity, Away - 1, false, false));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void WaitsForFullscreenAppsAndFileTransfers(bool fullscreen, bool transferring) =>
        Assert.False(AutomaticUpdateInstallPolicy.ShouldInstall(default, Away, fullscreen, transferring));

    [Fact]
    public void WaitsForOpenFolioWindows()
    {
        MemoryCleanupActivitySnapshot[] busy =
        [
            new() { IsWidgetInteractionActive = true },
            new() { IsSettingsOpen = true },
            new() { IsOnboardingOpen = true },
            new() { IsSearchPopupVisible = true },
            new() { IsDesktopOrganizationOpen = true }
        ];

        Assert.All(busy, activity =>
            Assert.False(AutomaticUpdateInstallPolicy.ShouldInstall(activity, Away, false, false)));
    }
}

/// <summary>
/// Gate table for the background auto-download. The stakes: downloading on
/// a metered connection burns a cellular data plan; double-downloading
/// wastes the transfer and races two writers onto the same temp file.
/// </summary>
public sealed class UpdateAutoDownloadPolicyTests
{
    [Fact]
    public void HappyPath_DownloadsInBackground()
    {
        Assert.True(UpdateAutoDownloadPolicy.ShouldAutoDownload(
            autoDownloadEnabled: true,
            isDirectInstallerDelivery: true,
            isMeteredConnection: false,
            isDownloadInProgress: false,
            hasReadyInstaller: false));
    }

    [Theory]
    [InlineData(false, true, false, false, false)]
    [InlineData(true, false, false, false, false)]
    [InlineData(true, true, true, false, false)]
    [InlineData(true, true, false, true, false)]
    [InlineData(true, true, false, false, true)]
    public void BlockedPaths_SkipTheDownload(
        bool enabled, bool direct, bool metered, bool inProgress, bool ready)
    {
        Assert.False(UpdateAutoDownloadPolicy.ShouldAutoDownload(
            enabled, direct, metered, inProgress, ready));
    }
}

/// <summary>
/// Decision table for the update status badge: the transient operations win
/// over the outcome states, and any waiting update (available or already
/// downloaded) reads as amber attention — the color that says "there is
/// something for you to do here", PowerToys' semantics.
/// </summary>
public sealed class UpdateStatusBadgePolicyTests
{
    [Fact]
    public void UpToDate_IsGreenSuccess()
    {
        Assert.Equal(
            UpdateStatusBadgeStates.Success,
            UpdateStatusBadgePolicy.GetStateName(
                isCheckingForUpdates: false,
                isDownloadingUpdate: false,
                lastDownloadFailed: false,
                hasUpdateManifest: false));
    }

    [Fact]
    public void UpdateAvailable_IsAmberAttention()
    {
        Assert.Equal(
            UpdateStatusBadgeStates.Attention,
            UpdateStatusBadgePolicy.GetStateName(
                isCheckingForUpdates: false,
                isDownloadingUpdate: false,
                lastDownloadFailed: false,
                hasUpdateManifest: true));
    }

    [Fact]
    public void CheckingAndDownloading_BeatOutcomeStates()
    {
        Assert.Equal(
            UpdateStatusBadgeStates.Checking,
            UpdateStatusBadgePolicy.GetStateName(
                isCheckingForUpdates: true,
                isDownloadingUpdate: false,
                lastDownloadFailed: true,
                hasUpdateManifest: true));
        Assert.Equal(
            UpdateStatusBadgeStates.Downloading,
            UpdateStatusBadgePolicy.GetStateName(
                isCheckingForUpdates: false,
                isDownloadingUpdate: true,
                lastDownloadFailed: true,
                hasUpdateManifest: true));
    }

    [Fact]
    public void DownloadFailure_IsError_UnlessWorkIsInFlight()
    {
        Assert.Equal(
            UpdateStatusBadgeStates.Error,
            UpdateStatusBadgePolicy.GetStateName(
                isCheckingForUpdates: false,
                isDownloadingUpdate: false,
                lastDownloadFailed: true,
                hasUpdateManifest: true));
    }
}
