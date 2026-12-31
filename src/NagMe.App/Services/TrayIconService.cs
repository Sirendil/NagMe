using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using NagMe.Core.Models;
using Forms = System.Windows.Forms;
using MediaColor = System.Windows.Media.Color;

namespace NagMe.App.Services;

public sealed class TrayIconService : IDisposable
{
    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool DestroyIcon(IntPtr handle);

    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly Forms.ToolStripMenuItem _showHideItem;
    private readonly Forms.ToolStripMenuItem _compactItem;
    private readonly Forms.ToolStripMenuItem _ghostModeItem;
    private readonly Forms.ToolStripMenuItem _desktopModeItem;
    private readonly Forms.ToolStripMenuItem _floatingModeItem;
    private readonly Forms.ToolStripMenuItem _topmostItem;
    private readonly Forms.ToolStripMenuItem _lockPosItem;
    private readonly Forms.ToolStripMenuItem _quietOffItem;
    private readonly Forms.ToolStripMenuItem _quiet30mItem;
    private readonly Forms.ToolStripMenuItem _quiet1hItem;
    private readonly Forms.ToolStripMenuItem _quiet2hItem;
    private readonly Forms.ToolStripMenuItem _quietIndefItem;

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
        var menu = new Forms.ContextMenuStrip();

        _showHideItem = new Forms.ToolStripMenuItem("Показать / Скрыть");
        _showHideItem.Click += (_, _) => ToggleVisibilityRequested?.Invoke();

        _compactItem = new Forms.ToolStripMenuItem("Компактный режим");
        _compactItem.Click += (_, _) => ToggleCompactRequested?.Invoke();

        _ghostModeItem = new Forms.ToolStripMenuItem("Почти прозрачный (при наведении)");
        _ghostModeItem.Click += (_, _) => ToggleGhostModeRequested?.Invoke();

        var modeMenu = new Forms.ToolStripMenuItem("Режим окна");
        _desktopModeItem = new Forms.ToolStripMenuItem("На рабочем столе");
        _desktopModeItem.Click += (_, _) => WindowModeRequested?.Invoke(WidgetWindowMode.DesktopPinned);
        _floatingModeItem = new Forms.ToolStripMenuItem("Плавающее окно");
        _floatingModeItem.Click += (_, _) => WindowModeRequested?.Invoke(WidgetWindowMode.Floating);
        modeMenu.DropDownItems.Add(_desktopModeItem);
        modeMenu.DropDownItems.Add(_floatingModeItem);

        _topmostItem = new Forms.ToolStripMenuItem("Поверх всех окон");
        _topmostItem.Click += (_, _) => ToggleTopmostRequested?.Invoke();

        _lockPosItem = new Forms.ToolStripMenuItem("Закрепить позицию");
        _lockPosItem.Click += (_, _) => ToggleLockPositionRequested?.Invoke();

        var quietMenu = new Forms.ToolStripMenuItem("Тихий режим");
        _quietOffItem = new Forms.ToolStripMenuItem("Выключен");
        _quietOffItem.Click += (_, _) => SetQuietModeRequested?.Invoke(null);
        _quiet30mItem = new Forms.ToolStripMenuItem("На 30 минут");
        _quiet30mItem.Click += (_, _) => SetQuietModeRequested?.Invoke(30);
        _quiet1hItem = new Forms.ToolStripMenuItem("На 1 час");
        _quiet1hItem.Click += (_, _) => SetQuietModeRequested?.Invoke(60);
        _quiet2hItem = new Forms.ToolStripMenuItem("На 2 часа");
        _quiet2hItem.Click += (_, _) => SetQuietModeRequested?.Invoke(120);
        _quietIndefItem = new Forms.ToolStripMenuItem("До отключения");
        _quietIndefItem.Click += (_, _) => SetQuietModeRequested?.Invoke(-1);
        quietMenu.DropDownItems.AddRange(new Forms.ToolStripItem[]
        {
            _quietOffItem, new Forms.ToolStripSeparator(),
            _quiet30mItem, _quiet1hItem, _quiet2hItem, _quietIndefItem
        });

        var settingsItem = new Forms.ToolStripMenuItem("Настройки...");
        settingsItem.Click += (_, _) => OpenSettingsRequested?.Invoke();

        var exitItem = new Forms.ToolStripMenuItem("Выход");
        exitItem.Click += (_, _) => ExitRequested?.Invoke();

        menu.Items.AddRange(new Forms.ToolStripItem[]
        {
            _showHideItem,
            _compactItem,
            _ghostModeItem,
            new Forms.ToolStripSeparator(),
            modeMenu,
            _topmostItem,
            _lockPosItem,
            new Forms.ToolStripSeparator(),
            quietMenu,
            settingsItem,
            new Forms.ToolStripSeparator(),
            exitItem
        });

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
            Text = "NagMe — Список дел",
            ContextMenuStrip = menu,
            Visible = true
        };

        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
                ShowOrFocusRequested?.Invoke();
        };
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
        _compactItem.Checked = settings.IsCompactMode;
        _ghostModeItem.Checked = settings.GhostHoverMode;
        _desktopModeItem.Checked = settings.WindowMode == WidgetWindowMode.DesktopPinned;
        _floatingModeItem.Checked = settings.WindowMode == WidgetWindowMode.Floating;
        _topmostItem.Checked = settings.AlwaysOnTop;
        _topmostItem.Enabled = true;
        _lockPosItem.Checked = settings.LockPosition;
        _quietOffItem.Checked = !isQuietActive;
        _quietIndefItem.Checked = settings.QuietModeEnabled && !settings.QuietModeUntilUtc.HasValue;
    }

    public void ShowNotification(string title, string message)
    {
        try
        {
            var safeTitle = string.IsNullOrWhiteSpace(title) ? "NagMe" : title;
            var safeMsg = string.IsNullOrWhiteSpace(message) ? "Напоминание о деле" : message;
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
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _currentIcon?.Dispose();
    }
}
