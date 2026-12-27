using System.ComponentModel;
using Folio.Contracts;
using Folio.Services;
using Folio.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Folio.Views.Dialogs;

/// <summary>
/// Everything about updates in one place: the version, the automatic setting,
/// the news, and one button for the next step. Installing closes this dialog
/// first, because it can open others.
/// </summary>
public sealed partial class SoftwareUpdatesDialog : ContentDialog
{
    private readonly SettingsViewModel _viewModel;
    private readonly LocalizationService _localization;
    private readonly ISettingsAppActions _appActions;
    private readonly bool _canInstallByItself =
        AppUpdateService.IsInstalledForCurrentUserOnly(AppContext.BaseDirectory);
    private bool _isRefreshing;
    private bool _hasChecked;

    public SoftwareUpdatesDialog(
        SettingsViewModel viewModel,
        LocalizationService localization,
        ISettingsAppActions appActions)
    {
        _viewModel = viewModel;
        _localization = localization;
        _appActions = appActions;
        InitializeComponent();

        HeadingText.Text = localization.T("Settings.Updates.Title");
        VersionText.Text = $"Folio {viewModel.AppVersion}";
        AutomaticText.Text = localization.T("Settings.Updates.Automatic");
        AutomaticPanel.Visibility = viewModel.UpdateAutoDownloadVisibility;
        FeatureTourButton.Content = localization.T("Settings.Updates.FeatureTour");
        WhatsNewButton.Content = localization.T("Settings.Updates.WhatsNew");
        AutomationProperties.SetName(this, HeadingText.Text);
        AutomationProperties.SetName(DismissButton, localization.T("Common.Close"));

        Opened += (_, _) => _viewModel.PropertyChanged += ViewModel_PropertyChanged;
        Closed += (_, _) => _viewModel.PropertyChanged -= ViewModel_PropertyChanged;
        Refresh();
    }

    /// <summary>The person asked to install, which continues after the dialog closed.</summary>
    public bool IsInstallRequested { get; private set; }

    private bool IsAutomatic => _viewModel.AutoCheckForUpdates && _viewModel.AutoDownloadUpdates;

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (DispatcherQueue.HasThreadAccess)
        {
            Refresh();
        }
        else
        {
            DispatcherQueue.TryEnqueue(Refresh);
        }
    }

    private void Refresh()
    {
        if (_isRefreshing)
        {
            return;
        }

        _isRefreshing = true;
        bool isBusy = _viewModel.IsCheckingForUpdates || _viewModel.IsDownloadingUpdate;
        bool isReady = _viewModel.HasUpdateAvailable && _viewModel.IsUpdateDownloaded;
        StatusText.Text = GetStatusText(isReady);
        DownloadProgress.Visibility = _viewModel.IsDownloadingUpdate ? Visibility.Visible : Visibility.Collapsed;
        DownloadProgress.IsIndeterminate = _viewModel.UpdateProgressIsIndeterminate;
        DownloadProgress.Value = _viewModel.UpdateProgressValue;

        AutomaticSwitch.IsOn = IsAutomatic;
        AutomaticDetailText.Text = _localization.T(
            !IsAutomatic ? "Settings.Updates.AutomaticOff" :
            _canInstallByItself ? "Settings.Updates.AutomaticOn" :
            "Settings.Updates.AutomaticNeedsPermission");

        ActionButton.IsEnabled = !isBusy;
        ActionButton.Content = _localization.T(
            _viewModel.IsCheckingForUpdates ? "Settings.Update.Status.Checking" :
            isReady ? "Settings.Updates.InstallAndRestart" :
            _viewModel.HasUpdateAvailable ? "Settings.Updates.DownloadAndInstall" :
            "Settings.Updates.Check");
        _isRefreshing = false;
    }

    private string GetStatusText(bool isReady)
    {
        if (isReady && IsAutomatic && _canInstallByItself)
        {
            return _localization.Format(
                "Settings.Updates.InstallsAfterClose",
                _viewModel.LatestUpdateManifest?.Version ?? string.Empty);
        }

        if (_viewModel.IsCheckingForUpdates || _viewModel.IsDownloadingUpdate || _viewModel.HasUpdateAvailable)
        {
            return _viewModel.UpdateStatusText;
        }

        return _hasChecked
            ? $"{_viewModel.UpdateStatusText}\n{_viewModel.UpdateDetailText}"
            : _localization.T("Settings.Updates.Idle");
    }

    private void AutomaticSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        if (_isRefreshing || AutomaticSwitch.IsOn == IsAutomatic)
        {
            return;
        }

        // Off keeps looking for updates and only stops installing them.
        bool isOn = AutomaticSwitch.IsOn;
        if (isOn)
        {
            _viewModel.AutoCheckForUpdates = true;
        }

        _viewModel.AutoDownloadUpdates = isOn;
        Refresh();
    }

    private async void ActionButton_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.HasUpdateAvailable)
        {
            IsInstallRequested = true;
            Hide();
            return;
        }

        _hasChecked = true;
        await _viewModel.CheckForUpdatesAsync();
        Refresh();
    }

    private void FeatureTourButton_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        _appActions.ShowOnboarding();
    }

    private void WhatsNewButton_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        _appActions.ShowWhatsNew();
    }

    private void DismissButton_Click(object sender, RoutedEventArgs e) => Hide();
}
