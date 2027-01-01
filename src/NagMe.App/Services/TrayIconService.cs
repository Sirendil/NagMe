using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using NagMe.App.Interop;
using NagMe.Core.Models;
using ContextMenu = System.Windows.Controls.ContextMenu;
using MenuItem = System.Windows.Controls.MenuItem;
using Separator = System.Windows.Controls.Separator;
using Forms = System.Windows.Forms;
using MediaBrush = System.Windows.Media.Brush;
using MediaBrushes = System.Windows.Media.Brushes;
using MediaColor = System.Windows.Media.Color;
using MediaFontFamily = System.Windows.Media.FontFamily;

namespace NagMe.App.Services;

public sealed class TrayIconService : IDisposable
{
    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool DestroyIcon(IntPtr handle);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly ContextMenu _trayMenu;
    private readonly MenuItem _showHideItem;
    private readonly MenuItem _compactItem;
    private readonly MenuItem _ghostModeItem;
    private readonly MenuItem _modeMenu;
    private readonly MenuItem _desktopModeItem;
    private readonly MenuItem _floatingModeItem;
    private readonly MenuItem _topmostItem;
    private readonly MenuItem _lockPosItem;
    private readonly MenuItem _quietMenu;
    private readonly MenuItem _quietOffItem;
    private readonly MenuItem _quiet30mItem;
    private readonly MenuItem _quiet1hItem;
    private readonly MenuItem _quiet2hItem;
    private readonly MenuItem _quietIndefItem;
    private readonly MenuItem _settingsItem;
    private readonly MenuItem _exitItem;

    internal ContextMenu TrayMenuForCapture => _trayMenu;

    private Window? _menuHostWindow;
    private Icon? _currentIcon;
    private readonly bool _usingCustomAppIcon;

    public event Action? ShowOrFocusRequested;
    public event Action? ToggleVisibilityRequested;
    public event Action? ToggleCompactRequested;
    public event Action? ToggleGhostModeRequested;
    public event Action<WidgetWindowMode>? WindowModeRequested;
    public event Action? ToggleTopmostRequested;
    public event Action? ToggleLockPositionRequested;
    public event Action<int?>? SetQuietModeRequested; // null=off, -1=indefinite, >0=minutes
    public event Action? OpenSettingsRequested;
    public event Action? ExitRequested;

    public TrayIconService(MediaColor accentColor)
    {
        _trayMenu = new ContextMenu();
        _trayMenu.Closed += (_, _) => _menuHostWindow?.Hide();

        _showHideItem = CreateMenuItem(LocalizationManager.Get("Str_Tray_ShowHide"), "\uE8A7");
        _showHideItem.Click += (_, _) => ToggleVisibilityRequested?.Invoke();

        _compactItem = CreateMenuItem(LocalizationManager.Get("Str_Tray_Compact"), "\uE921");
        _compactItem.Click += (_, _) => ToggleCompactRequested?.Invoke();

        _ghostModeItem = CreateMenuItem(LocalizationManager.Get("Str_Tray_Ghost"), "\uED1A");
        _ghostModeItem.Click += (_, _) => ToggleGhostModeRequested?.Invoke();

        _modeMenu = CreateMenuItem(LocalizationManager.Get("Str_Tray_WindowMode"), "\uE7F4");
        _desktopModeItem = CreateMenuItem(LocalizationManager.Get("Str_Tray_DesktopMode"));
        _desktopModeItem.Click += (_, _) => WindowModeRequested?.Invoke(WidgetWindowMode.DesktopPinned);
        _floatingModeItem = CreateMenuItem(LocalizationManager.Get("Str_Tray_FloatingMode"));
        _floatingModeItem.Click += (_, _) => WindowModeRequested?.Invoke(WidgetWindowMode.Floating);
        _modeMenu.Items.Add(_desktopModeItem);
        _modeMenu.Items.Add(_floatingModeItem);

        _topmostItem = CreateMenuItem(LocalizationManager.Get("Str_Tray_AlwaysOnTop"), "\uE718");
        _topmostItem.Click += (_, _) => ToggleTopmostRequested?.Invoke();

        _lockPosItem = CreateMenuItem(LocalizationManager.Get("Str_Tray_LockPosition"), "\uE72E");
        _lockPosItem.Click += (_, _) => ToggleLockPositionRequested?.Invoke();

        _quietMenu = CreateMenuItem(LocalizationManager.Get("Str_Tray_QuietMode"), "\uEA8F");
        _quietOffItem = CreateMenuItem(LocalizationManager.Get("Str_Tray_QuietOff"));
        _quietOffItem.Click += (_, _) => SetQuietModeRequested?.Invoke(null);
        _quiet30mItem = CreateMenuItem(LocalizationManager.Get("Str_Quiet_30m"));
        _quiet30mItem.Click += (_, _) => SetQuietModeRequested?.Invoke(30);
        _quiet1hItem = CreateMenuItem(LocalizationManager.Get("Str_Quiet_1h"));
        _quiet1hItem.Click += (_, _) => SetQuietModeRequested?.Invoke(60);
        _quiet2hItem = CreateMenuItem(LocalizationManager.Get("Str_Quiet_2h"));
        _quiet2hItem.Click += (_, _) => SetQuietModeRequested?.Invoke(120);
        _quietIndefItem = CreateMenuItem(LocalizationManager.Get("Str_Quiet_UntilOff"));
        _quietIndefItem.Click += (_, _) => SetQuietModeRequested?.Invoke(-1);
        _quietMenu.Items.Add(_quietOffItem);
        _quietMenu.Items.Add(new Separator());
        _quietMenu.Items.Add(_quiet30mItem);
        _quietMenu.Items.Add(_quiet1hItem);
        _quietMenu.Items.Add(_quiet2hItem);
        _quietMenu.Items.Add(_quietIndefItem);

        _settingsItem = CreateMenuItem(LocalizationManager.Get("Str_Tray_Settings"), "\uE713");
        _settingsItem.Click += (_, _) => OpenSettingsRequested?.Invoke();

        _exitItem = CreateMenuItem(LocalizationManager.Get("Str_Tray_Exit"), "\uE7E8", "DangerBrush");
        _exitItem.Click += (_, _) => ExitRequested?.Invoke();

        _trayMenu.Items.Add(_showHideItem);
        _trayMenu.Items.Add(_compactItem);
        _trayMenu.Items.Add(_ghostModeItem);
        _trayMenu.Items.Add(new Separator());
        _trayMenu.Items.Add(_modeMenu);
        _trayMenu.Items.Add(_topmostItem);
        _trayMenu.Items.Add(_lockPosItem);
        _trayMenu.Items.Add(new Separator());
        _trayMenu.Items.Add(_quietMenu);
        _trayMenu.Items.Add(_settingsItem);
        _trayMenu.Items.Add(new Separator());
        _trayMenu.Items.Add(_exitItem);

        var customIcon = LoadAppIcon();
        if (customIcon != null)
        {
            _currentIcon = customIcon;
            _usingCustomAppIcon = true;
        }
        else
        {
            _currentIcon = CreateAccentIcon(accentColor);
            _usingCustomAppIcon = false;
        }

        _notifyIcon = new Forms.NotifyIcon
        {
            Icon = _currentIcon,
            Text = LocalizationManager.Get("Str_Tray_Tooltip"),
            ContextMenuStrip = null,
            Visible = true
        };

        LocalizationManager.LanguageChanged += RefreshLocalization;

        _notifyIcon.MouseUp += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
            {
                ShowOrFocusRequested?.Invoke();
            }
            else if (e.Button == Forms.MouseButtons.Right)
            {
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(ShowTrayMenu);
            }
        };
    }

    private void EnsureMenuHostWindow()
    {
        if (_menuHostWindow != null)
            return;

        _menuHostWindow = new Window
        {
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = MediaBrushes.Transparent,
            ShowInTaskbar = false,
            ShowActivated = true,
            Topmost = true,
            ResizeMode = ResizeMode.NoResize,
            Width = 1,
            Height = 1
        };
        _menuHostWindow.SourceInitialized += (_, _) =>
        {
            DesktopWindowHelper.ApplyToolWindowAndRoundedCorners(_menuHostWindow);
        };
        _menuHostWindow.Deactivated += (_, _) =>
        {
            if (_trayMenu.IsOpen)
            {
                _trayMenu.IsOpen = false;
            }
        };
    }

    private void ShowTrayMenu()
    {
        EnsureMenuHostWindow();
        if (_menuHostWindow == null)
            return;

        var cursor = Forms.Control.MousePosition;
        double scaleX = 1.0;
        double scaleY = 1.0;

        var source = PresentationSource.FromVisual(_menuHostWindow);
        if (source?.CompositionTarget != null)
        {
            var m = source.CompositionTarget.TransformFromDevice;
            scaleX = m.M11;
            scaleY = m.M22;
        }
        else
        {
            using var g = Graphics.FromHwnd(IntPtr.Zero);
            scaleX = 96.0 / g.DpiX;
            scaleY = 96.0 / g.DpiY;
        }

        _menuHostWindow.Left = cursor.X * scaleX;
        _menuHostWindow.Top = cursor.Y * scaleY;
        _menuHostWindow.Show();

        var hwnd = new WindowInteropHelper(_menuHostWindow).Handle;
        if (hwnd != IntPtr.Zero)
        {
            SetForegroundWindow(hwnd);
        }
        _menuHostWindow.Activate();

        _trayMenu.PlacementTarget = _menuHostWindow;
        _trayMenu.Placement = PlacementMode.MousePoint;
        _trayMenu.IsOpen = true;
    }

    private static MenuItem CreateMenuItem(string header, string? glyph = null, string brushResourceKey = "TextSecondaryBrush")
    {
        var item = new MenuItem { Header = header };
        if (!string.IsNullOrEmpty(glyph))
        {
            item.Icon = MakeGlyphIcon(glyph, brushResourceKey);
        }
        return item;
    }

    private static TextBlock MakeGlyphIcon(string glyph, string brushResourceKey)
    {
        var tb = new TextBlock
        {
            Text = glyph,
            FontSize = 12.5,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Center
        };

        if (System.Windows.Application.Current?.TryFindResource("IconFont") is MediaFontFamily iconFont)
        {
            tb.FontFamily = iconFont;
        }
        else
        {
            tb.FontFamily = new MediaFontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        }

        tb.SetResourceReference(TextBlock.ForegroundProperty, brushResourceKey);
        return tb;
    }

    public void UpdateAccentColor(MediaColor accentColor)
    {
        if (_usingCustomAppIcon)
            return;

        var newIcon = CreateAccentIcon(accentColor);
        var oldIcon = _currentIcon;
        _currentIcon = newIcon;
        _notifyIcon.Icon = newIcon;
        oldIcon?.Dispose();
    }

    private static Icon? LoadAppIcon()
    {
        try
        {
            var uri = new Uri("pack://application:,,,/Assets/NagMe.ico", UriKind.Absolute);
            var streamInfo = System.Windows.Application.GetResourceStream(uri);
            if (streamInfo?.Stream == null)
                return null;

            using var stream = streamInfo.Stream;
            return new Icon(stream, Forms.SystemInformation.SmallIconSize);
        }
        catch
        {
            return null;
        }
    }

    public void UpdateState(AppSettings settings, bool isQuietActive)
    {
        void Apply()
        {
            _compactItem.IsChecked = settings.IsCompactMode;
            _ghostModeItem.IsChecked = settings.GhostHoverMode;
            _desktopModeItem.IsChecked = settings.WindowMode == WidgetWindowMode.DesktopPinned;
            _floatingModeItem.IsChecked = settings.WindowMode == WidgetWindowMode.Floating;
            _topmostItem.IsChecked = settings.AlwaysOnTop;
            _topmostItem.IsEnabled = true;
            _lockPosItem.IsChecked = settings.LockPosition;
            _quietOffItem.IsChecked = !isQuietActive;
            _quietIndefItem.IsChecked = settings.QuietModeEnabled && !settings.QuietModeUntilUtc.HasValue;
        }

        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null && !dispatcher.CheckAccess())
            dispatcher.Invoke(Apply);
        else
            Apply();
    }

    public void RefreshLocalization()
    {
        void Apply()
        {
            _showHideItem.Header = LocalizationManager.Get("Str_Tray_ShowHide");
            _compactItem.Header = LocalizationManager.Get("Str_Tray_Compact");
            _ghostModeItem.Header = LocalizationManager.Get("Str_Tray_Ghost");
            _modeMenu.Header = LocalizationManager.Get("Str_Tray_WindowMode");
            _desktopModeItem.Header = LocalizationManager.Get("Str_Tray_DesktopMode");
            _floatingModeItem.Header = LocalizationManager.Get("Str_Tray_FloatingMode");
            _topmostItem.Header = LocalizationManager.Get("Str_Tray_AlwaysOnTop");
            _lockPosItem.Header = LocalizationManager.Get("Str_Tray_LockPosition");
            _quietMenu.Header = LocalizationManager.Get("Str_Tray_QuietMode");
            _quietOffItem.Header = LocalizationManager.Get("Str_Tray_QuietOff");
            _quiet30mItem.Header = LocalizationManager.Get("Str_Quiet_30m");
            _quiet1hItem.Header = LocalizationManager.Get("Str_Quiet_1h");
            _quiet2hItem.Header = LocalizationManager.Get("Str_Quiet_2h");
            _quietIndefItem.Header = LocalizationManager.Get("Str_Quiet_UntilOff");
            _settingsItem.Header = LocalizationManager.Get("Str_Tray_Settings");
            _exitItem.Header = LocalizationManager.Get("Str_Tray_Exit");
            _notifyIcon.Text = LocalizationManager.Get("Str_Tray_Tooltip");
        }

        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher != null && !dispatcher.CheckAccess())
            dispatcher.Invoke(Apply);
        else
            Apply();
    }

    public void ShowNotification(string title, string message)
    {
        try
        {
            var safeTitle = string.IsNullOrWhiteSpace(title) ? "NagMe" : title;
            var safeMsg = string.IsNullOrWhiteSpace(message) ? LocalizationManager.Get("Str_Tray_DefaultAlertMsg") : message;
            _notifyIcon.ShowBalloonTip(5000, safeTitle, safeMsg, Forms.ToolTipIcon.Info);
        }
        catch
        {
            // Ignore balloon tip errors
        }
    }

    private static Icon CreateAccentIcon(MediaColor accent)
    {
        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        using var path = RoundedRect(new RectangleF(2, 2, 28, 28), 7);
        using var bgBrush = new SolidBrush(Color.FromArgb(255, accent.R, accent.G, accent.B));
        g.FillPath(bgBrush, path);

        double lum = (0.299 * accent.R + 0.587 * accent.G + 0.114 * accent.B) / 255.0;
        var fg = lum > 0.62 ? Color.FromArgb(255, 24, 24, 28) : Color.White;
        using var pen = new Pen(fg, 3.2f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };

        g.DrawLines(pen, new[]
        {
            new PointF(9, 16.5f),
            new PointF(14, 21.5f),
            new PointF(23, 11f)
        });

        IntPtr hIcon = bmp.GetHicon();
        try
        {
            using var tmp = Icon.FromHandle(hIcon);
            return (Icon)tmp.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    private static GraphicsPath RoundedRect(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        float d = radius * 2;
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public void Dispose()
    {
        LocalizationManager.LanguageChanged -= RefreshLocalization;
        try
        {
            _trayMenu.IsOpen = false;
        }
        catch { }

        try
        {
            _menuHostWindow?.Close();
            _menuHostWindow = null;
        }
        catch { }

        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _currentIcon?.Dispose();
    }
}
