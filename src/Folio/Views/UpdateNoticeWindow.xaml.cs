using Folio.Helpers;
using Folio.Platform;
using Folio.Services;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using WinRT.Interop;

namespace Folio.Views;

public enum UpdateNoticeChoice
{
    /// <summary>The countdown ran out.</summary>
    None,
    InstallNow,
    Later
}

/// <summary>
/// The short notice before an update installs itself: a countdown in the
/// corner of the screen that never takes the keyboard from what the person is
/// doing.
/// </summary>
public sealed partial class UpdateNoticeWindow : Window
{
    private const int NoticeWidth = 360;
    private const int NoticeHeight = 132;
    private const int ScreenMargin = 14;

    private readonly LocalizationService _localizationService;
    private readonly string _version;
    private readonly DateTimeOffset _endsAt;
    private readonly DispatcherQueueTimer _timer;
    private bool _isClosed;

    public UpdateNoticeWindow(
        string version,
        TimeSpan duration,
        ThemeService themeService,
        LocalizationService localizationService)
    {
        _version = version;
        _localizationService = localizationService;
        InitializeComponent();

        IntPtr hWnd = WindowNative.GetWindowHandle(this);
        AppWindow appWindow = AppWindow.GetFromWindowId(Win32Interop.GetWindowIdFromWindow(hWnd));
        WindowShellState.TryHideFromSwitchers(appWindow);
        WindowShellState.TryApplyBorderlessOverlappedPresenter(appWindow);
        int extendedStyle = Win32Helper.GetWindowLong(hWnd, Win32Helper.GWL_EXSTYLE) |
            Win32Helper.WS_EX_TOOLWINDOW |
            Win32Helper.WS_EX_NOACTIVATE |
            Win32Helper.WS_EX_TOPMOST;
        _ = Win32Helper.SetWindowLongPtr(hWnd, Win32Helper.GWL_EXSTYLE, new IntPtr(extendedStyle));
        if (appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsAlwaysOnTop = true;
        }

        int roundedCorners = 2;
        _ = Win32Helper.DwmSetWindowAttribute(
            hWnd,
            Win32Helper.DWMWA_WINDOW_CORNER_PREFERENCE,
            ref roundedCorners,
            sizeof(int));
        themeService.TrackWindow(this);

        Title = localizationService.T("Settings.Updates.Title");
        DetailText.Text = localizationService.T("Tray.UpdateNotice.Detail");
        LaterButton.Content = localizationService.T("Tray.UpdateNotice.Later");
        InstallButton.Content = localizationService.T("Tray.UpdateInstallNow");
        AutomationProperties.SetLiveSetting(
            TitleText,
            Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);

        _endsAt = DateTimeOffset.Now + duration;
        _timer = DispatcherQueue.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(500);
        _timer.Tick += Timer_Tick;
        Closed += UpdateNoticeWindow_Closed;
        UpdateCountdown();

        // Moving first puts the window on the right screen, whose scale the
        // final size needs.
        Windows.Graphics.RectInt32 workArea =
            DisplayArea.GetFromWindowId(appWindow.Id, DisplayAreaFallback.Primary) is { } current
                ? (DisplayArea.Primary ?? current).WorkArea
                : default;
        appWindow.Move(new Windows.Graphics.PointInt32(workArea.X, workArea.Y));
        double scale = Win32Helper.GetDpiScaleForWindow(hWnd, null);
        int width = (int)Math.Ceiling(NoticeWidth * scale);
        int height = (int)Math.Ceiling(NoticeHeight * scale);
        int margin = (int)Math.Ceiling(ScreenMargin * scale);
        appWindow.MoveAndResize(new Windows.Graphics.RectInt32(
            workArea.X + workArea.Width - width - margin,
            workArea.Y + workArea.Height - height - margin,
            width,
            height));
        appWindow.Show(activateWindow: false);
        _timer.Start();
    }

    /// <summary>Raised once, after the window closed on a choice or at zero.</summary>
    public event Action<UpdateNoticeChoice>? Finished;

    /// <summary>Takes the notice away without a choice, for example when a game starts.</summary>
    public void Dismiss()
    {
        if (!_isClosed)
        {
            Close();
        }
    }

    private void Timer_Tick(DispatcherQueueTimer sender, object args)
    {
        if (DateTimeOffset.Now >= _endsAt)
        {
            Finish(UpdateNoticeChoice.None);
            return;
        }

        UpdateCountdown();
    }

    private void UpdateCountdown()
    {
        int seconds = Math.Max(1, (int)Math.Ceiling((_endsAt - DateTimeOffset.Now).TotalSeconds));
        string text = _localizationService.Format("Tray.UpdateNotice.Countdown", _version, seconds);
        if (TitleText.Text != text)
        {
            TitleText.Text = text;
        }
    }

    private void Finish(UpdateNoticeChoice choice)
    {
        if (_isClosed)
        {
            return;
        }

        Close();
        Finished?.Invoke(choice);
    }

    private void LaterButton_Click(object sender, RoutedEventArgs e) => Finish(UpdateNoticeChoice.Later);

    private void InstallButton_Click(object sender, RoutedEventArgs e) => Finish(UpdateNoticeChoice.InstallNow);

    private void UpdateNoticeWindow_Closed(object sender, WindowEventArgs args)
    {
        _isClosed = true;
        _timer.Stop();
        _timer.Tick -= Timer_Tick;
        Closed -= UpdateNoticeWindow_Closed;
    }
}
