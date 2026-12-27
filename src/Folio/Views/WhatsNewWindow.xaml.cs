using Folio.Helpers;
using Folio.Platform;
using Folio.Services;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Shapes;
using Windows.System;
using WinRT.Interop;

namespace Folio.Views;

/// <summary>
/// The news of the running version, one page at a time: a sample picture next
/// to a short text. Opens once after an update, and from the Updates window in
/// Settings.
/// </summary>
public sealed partial class WhatsNewWindow : Window
{
    private const int DesiredWidth = 960;
    private const int DesiredHeight = 720;
    private const int WorkAreaMargin = 48;

    private readonly LocalizationService _localizationService;
    private readonly Action<string> _openSettings;
    private readonly Action _openReleaseNotes;
    private readonly AppWindow _appWindow;
    private readonly IntPtr _hWnd;
    private int _index;
    private bool _isEnlarged;

    public WhatsNewWindow(
        ThemeService themeService,
        LocalizationService localizationService,
        Action<string> openSettings,
        Action openReleaseNotes)
    {
        _localizationService = localizationService;
        _openSettings = openSettings;
        _openReleaseNotes = openReleaseNotes;
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        _hWnd = WindowNative.GetWindowHandle(this);
        _appWindow = AppWindow.GetFromWindowId(Win32Interop.GetWindowIdFromWindow(_hWnd));
        AppBranding.ApplyWindowIcon(_appWindow);
        if (_appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            // Close is a button of the page, as on the other pages of a tour.
            presenter.SetBorderAndTitleBar(hasBorder: true, hasTitleBar: false);
        }

        themeService.TrackWindow(this);
        _localizationService.LanguageChanged += ShowStep;
        Closed += WhatsNewWindow_Closed;
        ResizeAndCenter();
        ShowStep();
    }

    public void ShowWindow(bool activate)
    {
        _appWindow.Show(activate);
        Win32Helper.BringWindowTemporarilyToFront(_hWnd);
        if (activate)
        {
            Activate();
            _ = Win32Helper.SetForegroundWindow(_hWnd);
            NextButton.Focus(FocusState.Programmatic);
        }
    }

    private void ShowStep()
    {
        IReadOnlyList<WhatsNewStep> steps = WhatsNewContent.Steps;
        WhatsNewStep step = steps[_index];
        bool isLast = _index == steps.Count - 1;

        Title = _localizationService.Format("WhatsNew.WindowTitle", WhatsNewContent.Version);
        HeaderText.Text = Title;
        CloseButton.Content = _localizationService.T("Common.Close");
        CountText.Text = _localizationService.Format("WhatsNew.Count", _index + 1, steps.Count);
        TitleText.Text = _localizationService.T(step.TitleKey);
        BodyText.Text = _localizationService.T(step.BodyKey);
        SettingsButton.Visibility = step.SettingsTextKey is null ? Visibility.Collapsed : Visibility.Visible;
        SettingsButton.Content = step.SettingsTextKey is { } key ? _localizationService.T(key) : null;
        ReleaseNotesButton.Visibility = isLast ? Visibility.Visible : Visibility.Collapsed;
        ReleaseNotesButton.Content = _localizationService.T("WhatsNew.ReleaseNotes");
        BackButton.Content = _localizationService.T("Onboarding.Back");
        BackButton.Visibility = _index > 0 ? Visibility.Visible : Visibility.Collapsed;
        NextButton.Content = _localizationService.T(isLast ? "WhatsNew.Done" : "Onboarding.Next");

        UpdatesPicture.Visibility = VisibleFor(step, WhatsNewPicture.Updates);
        ItemsInPlacePicture.Visibility = VisibleFor(step, WhatsNewPicture.ItemsInPlace);
        DesktopIconsPicture.Visibility = VisibleFor(step, WhatsNewPicture.DesktopIcons);
        SampleNoticeTitle.Text = _localizationService.Format(
            "Tray.UpdateNotice.Countdown",
            WhatsNewContent.Version,
            (int)AutomaticUpdateInstallPolicy.NoticeDuration.TotalSeconds);
        SampleNoticeDetail.Text = _localizationService.T("Tray.UpdateNotice.Detail");
        SampleLaterText.Text = _localizationService.T("Tray.UpdateNotice.Later");
        SampleInstallText.Text = _localizationService.T("Tray.UpdateInstallNow");
        SampleHideIconsText.Text = _localizationService.T("DesktopIcons.Hide");
        SampleSettingsText.Text = _localizationService.T("Settings.WindowTitle");

        ProgressDots.Children.Clear();
        for (int i = 0; i < steps.Count; i++)
        {
            ProgressDots.Children.Add(new Rectangle
            {
                Style = (Style)RootGrid.Resources[i == _index ? "CurrentDotStyle" : "DotStyle"]
            });
        }

        ApplyEnlarged();
    }

    private static Visibility VisibleFor(WhatsNewStep step, WhatsNewPicture picture) =>
        step.Picture == picture ? Visibility.Visible : Visibility.Collapsed;

    private void ApplyEnlarged()
    {
        CopyColumn.Width = _isEnlarged ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        Body.ColumnSpacing = _isEnlarged ? 0 : 34;
        CopyPanel.Visibility = _isEnlarged ? Visibility.Collapsed : Visibility.Visible;
        // Enlarged, the picture fills the width and scrolls.
        PictureScroller.VerticalScrollBarVisibility =
            _isEnlarged ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
        PictureViewbox.Stretch = _isEnlarged
            ? Microsoft.UI.Xaml.Media.Stretch.Uniform
            : Microsoft.UI.Xaml.Media.Stretch.UniformToFill;
        EnlargeIcon.Glyph = _isEnlarged ? "\uE71F" : "\uE8A3";
        string label = _localizationService.T(_isEnlarged ? "WhatsNew.Shrink" : "WhatsNew.Enlarge");
        AutomationProperties.SetName(EnlargeButton, label);
        ToolTipService.SetToolTip(EnlargeButton, label);
    }

    private void Go(int index)
    {
        if (index < 0 || index >= WhatsNewContent.Steps.Count)
        {
            return;
        }

        _index = index;
        ShowStep();
    }

    private void EnlargeButton_Click(object sender, RoutedEventArgs e)
    {
        _isEnlarged = !_isEnlarged;
        ApplyEnlarged();
    }

    private void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        if (WhatsNewContent.Steps[_index].SettingsSection is { } section)
        {
            _openSettings(section);
            Close();
        }
    }

    private void ReleaseNotesButton_Click(object sender, RoutedEventArgs e)
    {
        _openReleaseNotes();
        Close();
    }

    private void BackButton_Click(object sender, RoutedEventArgs e) => Go(_index - 1);

    private void NextButton_Click(object sender, RoutedEventArgs e)
    {
        if (_index == WhatsNewContent.Steps.Count - 1)
        {
            Close();
            return;
        }

        Go(_index + 1);
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private void RootGrid_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        switch (e.Key)
        {
            case VirtualKey.Escape:
                e.Handled = true;
                Close();
                break;
            case VirtualKey.Right:
                e.Handled = true;
                Go(_index + 1);
                break;
            case VirtualKey.Left:
                e.Handled = true;
                Go(_index - 1);
                break;
        }
    }

    private void ResizeAndCenter()
    {
        Windows.Graphics.RectInt32 workArea =
            DisplayArea.GetFromWindowId(_appWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        double scale = Win32Helper.GetDpiScaleForWindow(_hWnd, RootGrid.XamlRoot);
        int margin = (int)(WorkAreaMargin * scale);
        int width = Math.Min((int)(DesiredWidth * scale), workArea.Width - margin);
        int height = Math.Min((int)(DesiredHeight * scale), workArea.Height - margin);
        _appWindow.MoveAndResize(new Windows.Graphics.RectInt32(
            workArea.X + (workArea.Width - width) / 2,
            workArea.Y + (workArea.Height - height) / 2,
            width,
            height));
    }

    private void WhatsNewWindow_Closed(object sender, WindowEventArgs args)
    {
        _localizationService.LanguageChanged -= ShowStep;
        Closed -= WhatsNewWindow_Closed;
        WindowsCompatibilityService.ReleaseTitleBarExtensions(this, _appWindow);
    }
}
