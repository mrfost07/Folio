using System.ComponentModel;
using Folio.Models;
using Folio.ViewModels;
using Folio.Views.Dialogs;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Folio.Views;

/// <summary>The Updates button at the bottom of the navigation and its dialog.</summary>
public sealed partial class SettingsWindow
{
    private void InitializeSoftwareUpdates()
    {
        SoftwareUpdatesVersionText.Text = ViewModel.AppVersion;
        ViewModel.PropertyChanged += SoftwareUpdates_ViewModelPropertyChanged;
        SettingsNavigationView.RegisterPropertyChangedCallback(
            NavigationView.IsPaneOpenProperty,
            (_, _) => RefreshSoftwareUpdatesButton());
        RefreshSoftwareUpdatesButton();
    }

    private void SoftwareUpdates_ViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SettingsViewModel.HasUpdateAvailable))
        {
            DispatcherQueue.TryEnqueue(RefreshSoftwareUpdatesButton);
        }
    }

    private void RefreshSoftwareUpdatesButton()
    {
        if (_isClosed)
        {
            return;
        }

        bool hasUpdate = ViewModel.HasUpdateAvailable;
        Visibility whenOpen = SettingsNavigationView.IsPaneOpen ? Visibility.Visible : Visibility.Collapsed;
        SoftwareUpdatesBrand.Visibility = whenOpen;
        SoftwareUpdatesText.Visibility = whenOpen;
        SoftwareUpdatesText.Text = _localizationService.T(
            hasUpdate ? "Settings.Updates.LinkAvailable" : "Settings.Updates.Link");
        SoftwareUpdatesDot.Visibility = hasUpdate ? Visibility.Visible : Visibility.Collapsed;
        SoftwareUpdatesIcon.Visibility = hasUpdate ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void SoftwareUpdatesButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SoftwareUpdatesDialog? dialog = null;
            await ShowDialogWhenFreeAsync(() => dialog = new SoftwareUpdatesDialog(
                ViewModel,
                _localizationService,
                _appActions)
            {
                XamlRoot = SettingsRoot.XamlRoot,
                RequestedTheme = SettingsRoot.ActualTheme
            });
            if (dialog?.IsInstallRequested == true)
            {
                await DownloadAndInstallUpdateAsync();
            }
        }
        catch (Exception ex)
        {
            App.Log($"[Update] The updates dialog failed: {ex}");
        }
    }

    /// <summary>The click said install, so nothing asks a second time.</summary>
    private async Task DownloadAndInstallUpdateAsync()
    {
        if (!ViewModel.IsUpdateDownloaded)
        {
            AppUpdateDownloadResult? result = await ViewModel.DownloadAvailableUpdateAsync();
            if (result is { Success: false, FailureKind: not AppUpdateDownloadFailureKind.Cancelled })
            {
                await ShowDownloadFailureDialogAsync(result);
            }
        }

        if (ViewModel.IsUpdateDownloaded)
        {
            await InstallDownloadedUpdateAsync();
        }
    }
}
