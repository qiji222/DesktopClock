using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace DesktopClock;

/// <summary>透明桌面时钟主窗口。</summary>
public partial class MainWindow : Window
{
    private readonly ClockConfig _cfg;
    private readonly string _configPath;
    private readonly DispatcherTimer _secondTimer = new();

    private IntPtr _hwnd;
    private bool _hovered;
    private bool _resizing;
    private string _resizeEdges = "";
    private Point _resizeStartMouse;
    private Rect _resizeStartRect;
    private string _lastText = "";
    private DateTime _lastWatch = DateTime.MinValue;

    public MainWindow(ClockConfig cfg, string configPath)
    {
        _cfg = cfg;
        _configPath = configPath;
        InitializeComponent();

        ApplyConfig();

        // 窗口创建完成后才能拿到 HWND 做原生样式设置
        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            ApplyNativeStyle();
            PlaceInitial();
            StartSecondTimer();
            StartWatcher();
        };

        Loaded += (_, _) => UpdateClock(force: true);
    }

    // ------------------------------------------------------------------ //
    // 配置应用
    // ------------------------------------------------------------------ //
    private void ApplyConfig()
    {
        FontFamily = new FontFamily(_cfg.FontFamily);
        ClockText.FontFamily = FontFamily;
        ClockText.FontSize = _cfg.FontSize;
        ClockText.FontWeight = _cfg.Bold ? FontWeights.Bold : FontWeights.Normal;
        ClockText.Foreground = new SolidColorBrush(ToColor(_cfg.RgbColor));
        Topmost = _cfg.Topmost;
        Width = 240;
        Height = 120;
    }

    private static Color ToColor(int[] rgb)
    {
        if (rgb is { Length: 3 })
        {
            return Color.FromArgb(255,
                (byte)Math.Clamp(rgb[0], 0, 255),
                (byte)Math.Clamp(rgb[1], 0, 255),
                (byte)Math.Clamp(rgb[2], 0, 255));
        }
        return Color.FromRgb(0, 255, 156);
    }

    // ------------------------------------------------------------------ //
    // 原生窗口属性
    // ------------------------------------------------------------------ //
    private void ApplyNativeStyle()
    {
        if (_hwnd == IntPtr.Zero) return;

        // 去掉任务栏图标、让窗口可以正常激活（滚轮/键盘/菜单一次生效）
        var ex = Native.GetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE);
        ex &= ~(Native.WS_EX_APPWINDOW | Native.WS_EX_TRANSPARENT);
        ex |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_LAYERED;
        if (_cfg.ClickThrough) ex |= Native.WS_EX_TRANSPARENT;
        Native.SetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE, ex);

        var style = Native.GetWindowLongPtr(_hwnd, Native.GWL_STYLE);
        style &= ~(Native.WS_CAPTION | Native.WS_THICKFRAME | Native.WS_SYSMENU);
        style |= Native.WS_POPUP;
        Native.SetWindowLongPtr(_hwnd, Native.GWL_STYLE, style);

        // 关掉 DWM 画的边框 / 圆角 / 阴影
        try
        {
            var noBorder = unchecked((int)0xFFFFFFFE);       // DWMWA_COLOR_NONE
            Native.DwmSetWindowAttribute(_hwnd, 34, ref noBorder, sizeof(int));
            var corner = 1;                                  // DWMWCP_DONOTROUND
            Native.DwmSetWindowAttribute(_hwnd, 33, ref corner, sizeof(int));
            var policy = 1;                                  // DWMNCRP_DISABLED
            Native.DwmSetWindowAttribute(_hwnd, 2, ref policy, sizeof(int));
        }
        catch
        {
        }

        if (_cfg.Topmost)
        {
            Native.SetWindowPos(_hwnd, new IntPtr(Native.HWND_TOPMOST), 0, 0, 0, 0,
                Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE |
                Native.SWP_NOOWNERZORDER | Native.SWP_FRAMECHANGED);
        }
    }

    private void PlaceInitial()
    {
        var wa = SystemParameters.WorkArea;
        if (_cfg.Position is { Length: 2 })
        {
            Left = _cfg.Position[0];
            Top = _cfg.Position[1];
        }
        else
        {
            Left = wa.Left + (wa.Width - Width) / 2;
            Top = wa.Top + (wa.Height - Height) / 2;
        }
    }

    // ------------------------------------------------------------------ //
    // 时间刷新（对齐整秒）
    // ------------------------------------------------------------------ //
    private void StartSecondTimer()
    {
        ScheduleNextSecond();
        _secondTimer.Tick += (_, _) =>
        {
            UpdateClock();
            ScheduleNextSecond();
        };
    }

    private void ScheduleNextSecond()
    {
        var now = DateTime.Now;
        var msToNext = 1000 - now.Millisecond;
        if (msToNext < 30) msToNext += 1000;
        _secondTimer.Interval = TimeSpan.FromMilliseconds(msToNext);
        _secondTimer.Start();
    }

    private void UpdateClock(bool force = false)
    {
        var text = FormatTime(DateTime.Now, _cfg.Format);
        if (force || text != _lastText)
        {
            _lastText = text;
            ClockText.Text = text;
        }
    }

    private static string FormatTime(DateTime now, string pattern)
    {
        if (string.IsNullOrEmpty(pattern)) return now.ToString("HH:mm");
        if (pattern.Contains('%'))
        {
            // 支持 %H:%M / %I:%M %p 等 strftime 风格
            var sb = new StringBuilder();
            for (var i = 0; i < pattern.Length; i++)
            {
                if (pattern[i] == '%' && i + 1 < pattern.Length)
                {
                    var c = pattern[++i];
                    sb.Append(c switch
                    {
                        'H' => now.Hour.ToString("00"),
                        'I' => (now.Hour % 12 == 0 ? 12 : now.Hour % 12).ToString("00"),
                        'M' => now.Minute.ToString("00"),
                        'S' => now.Second.ToString("00"),
                        'p' => now.Hour < 12 ? "AM" : "PM",
                        '%' => "%",
                        _ => c.ToString(),
                    });
                }
                else sb.Append(pattern[i]);
            }
            return sb.ToString();
        }
        // 直观写法：HH:MM / hh:MM:SS AM/PM
        var text = pattern
            .Replace("HH", now.Hour.ToString("00"))
            .Replace("hh", (now.Hour % 12 == 0 ? 12 : now.Hour % 12).ToString("00"))
            .Replace("MM", now.Minute.ToString("00"))
            .Replace("SS", now.Second.ToString("00"))
            .Replace("AM/PM", now.Hour < 12 ? "AM" : "PM");
        return text;
    }

    // ------------------------------------------------------------------ //
    // 悬停 / 拖动 / 缩放
    // ------------------------------------------------------------------ //
    private void Window_MouseEnter(object sender, MouseEventArgs e)
    {
        if (!_cfg.HoverEffect) return;
        _hovered = true;
        ApplyHoverVisual();
    }

    private void Window_MouseLeave(object sender, MouseEventArgs e)
    {
        if (_resizing) return;
        _hovered = false;
        ApplyHoverVisual();
    }

    private void ApplyHoverVisual()
    {
        if (_hovered && _cfg.HoverEffect)
        {
            // 圆角底板 + 淡描边 + 柔和投影（Windows 11 浮层风格）
            var bg = ToColor(_cfg.HoverBg);
            bg.A = (byte)Math.Clamp(_cfg.HoverBgAlpha * 255, 0, 255);
            HoverCard.Background = new SolidColorBrush(bg);
            HoverCard.Opacity = 1;
        }
        else
        {
            HoverCard.Opacity = 0;
        }
    }

    private void Window_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_cfg.HoverResize || !_hovered) return;
        var pos = e.GetPosition(this);
        var edges = HitEdges(pos.X, pos.Y);
        if (!_resizing)
        {
            Cursor = CursorFor(edges) ?? Cursors.Arrow;
        }
    }

    private static Cursor? CursorFor(string edges) => edges switch
    {
        "n" or "s" => Cursors.SizeNS,
        "e" or "w" => Cursors.SizeWE,
        "nw" or "se" => Cursors.SizeNWSE,
        "ne" or "sw" => Cursors.SizeNESW,
        _ => null,
    };

    private string HitEdges(double x, double y)
    {
        if (!_cfg.HoverResize) return "";
        var m = _cfg.ResizeHandle;
        var w = ActualWidth;
        var h = ActualHeight;
        if (x < 0 || y < 0 || x > w || y > h) return "";

        var left = x <= m;
        var right = x >= w - m;
        var top = y <= m;
        var bottom = y >= h - m;

        if (top && left) return "nw";
        if (top && right) return "ne";
        if (bottom && left) return "sw";
        if (bottom && right) return "se";
        if (left) return "w";
        if (right) return "e";
        if (top) return "n";
        if (bottom) return "s";
        return "";
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var pos = e.GetPosition(this);
        var edges = HitEdges(pos.X, pos.Y);
        if (edges.Length > 0 && _cfg.HoverResize)
        {
            _resizing = true;
            _resizeEdges = edges;
            _resizeStartMouse = e.GetPosition(this);
            _resizeStartRect = new Rect(Left, Top, Width, Height);
            CaptureMouse();
            Cursor = CursorFor(edges) ?? Cursors.Arrow;
            e.Handled = true;
            return;
        }
        // 否则拖动窗口
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            DragMove();
            e.Handled = true;
        }
    }

    private void Window_MouseMoveResize(MouseEventArgs e)
    {
        if (!_resizing) return;
        var cur = e.GetPosition(this);
        var dx = (cur.X - _resizeStartMouse.X) * _cfg.ResizeSensitivity;
        var dy = (cur.Y - _resizeStartMouse.Y) * _cfg.ResizeSensitivity;
        var nx = _resizeStartRect.X;
        var ny = _resizeStartRect.Y;
        var nw = _resizeStartRect.Width;
        var nh = _resizeStartRect.Height;

        if (_resizeEdges.Contains('e')) nw = Math.Max(40, _resizeStartRect.Width + dx);
        if (_resizeEdges.Contains('s')) nh = Math.Max(30, _resizeStartRect.Height + dy);
        if (_resizeEdges.Contains('w'))
        {
            nw = Math.Max(40, _resizeStartRect.Width - dx);
            nx = _resizeStartRect.X + (_resizeStartRect.Width - nw);
        }
        if (_resizeEdges.Contains('n'))
        {
            nh = Math.Max(30, _resizeStartRect.Height - dy);
            ny = _resizeStartRect.Y + (_resizeStartRect.Height - nh);
        }

        Width = nw;
        Height = nh;
        Left = nx;
        Top = ny;
        ClockText.FontSize = Math.Clamp(
            _resizeStartRect.Height <= 0 ? _cfg.FontSize : _cfg.FontSize * (nh / _resizeStartRect.Height),
            _cfg.MinFontSize, _cfg.MaxFontSize);
    }

    private void Window_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_resizing)
        {
            _resizing = false;
            _resizeEdges = "";
            ReleaseMouseCapture();
            Cursor = Cursors.Arrow;
        }
    }

    // 把缩放逻辑挂到 MouseMove 上（WPF 没有单独的 MouseMoveResize 事件）
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_resizing)
        {
            Window_MouseMoveResize(e);
            return;
        }
        Window_MouseMove(this, e);
    }

    // ------------------------------------------------------------------ //
    // 滚轮 / 菜单 / 键盘
    // ------------------------------------------------------------------ //
    private void Window_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        ChangeFont(e.Delta > 0 ? 1 : -1, 2);
        e.Handled = true;
    }

    private void ChangeFont(int direction, double step)
    {
        var newSize = Math.Clamp(ClockText.FontSize + direction * step, _cfg.MinFontSize, _cfg.MaxFontSize);
        if (Math.Abs(newSize - ClockText.FontSize) < 0.01) return;
        ClockText.FontSize = newSize;
        _cfg.FontSize = newSize;
        SaveConfig();
    }

    private void Window_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        var menu = new ContextMenu();
        menu.Items.Add(MenuItem("放大字号", (_, _) => ChangeFont(1, 4)));
        menu.Items.Add(MenuItem("缩小字号", (_, _) => ChangeFont(-1, 4)));
        menu.Items.Add(MenuItem("输入字号…", (_, _) => SetFontByInput()));
        menu.Items.Add(new Separator());
        menu.Items.Add(MenuItem("选择颜色…", (_, _) => PickColor()));
        menu.Items.Add(new Separator());
        menu.Items.Add(MenuItem("更透明  -", (_, _) => ChangeOpacity(-0.1)));
        menu.Items.Add(MenuItem("更不透明 +", (_, _) => ChangeOpacity(0.1)));
        menu.Items.Add(MenuItem("不透明度 100%", (_, _) => SetOpacity(1.0)));
        menu.Items.Add(new Separator());
        menu.Items.Add(MenuItem("退出", (_, _) => Close()));
        ApplyMenuStyle(menu);
        menu.IsOpen = true;
        e.Handled = true;
    }

    private static MenuItem MenuItem(string header, RoutedEventHandler handler)
    {
        var item = new MenuItem { Header = header };
        item.Click += handler;
        return item;
    }

    /// <summary>
    /// 只改配色：不替换任何 ControlTemplate，保留原生菜单的键盘导航、悬停高亮和点击行为。
    /// </summary>
    private static void ApplyMenuStyle(ContextMenu menu)
    {
        var bg = new SolidColorBrush(Color.FromArgb(0xE8, 0x1C, 0x1C, 0x1E));
        var border = new SolidColorBrush(Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF));
        var fg = new SolidColorBrush(Color.FromRgb(0xF2, 0xF2, 0xF2));
        var sep = new SolidColorBrush(Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF));

        // 菜单容器：深色底 + 细描边
        menu.Background = bg;
        menu.Foreground = fg;
        menu.BorderBrush = border;
        menu.BorderThickness = new Thickness(1);
        menu.Padding = new Thickness(4);
        menu.Margin = new Thickness(0);
        menu.SnapsToDevicePixels = true;
        menu.UseLayoutRounding = true;

        // 菜单项：浅色文字、留白，悬停高亮由 WPF 原生模板提供
        foreach (var item in menu.Items)
        {
            if (item is MenuItem mi)
            {
                mi.Foreground = fg;
                mi.Padding = new Thickness(10, 7, 16, 7);
                mi.FontSize = 13;
            }
            else if (item is Separator s)
            {
                s.Background = sep;
                s.Margin = new Thickness(8, 4, 8, 4);
            }
        }
    }

    private void SetFontByInput()
    {
        var value = NumberInputDialog.Show(
            "输入字号", "字号（磅）：", ClockText.FontSize,
            _cfg.MinFontSize, _cfg.MaxFontSize, this);
        if (value is double v && Math.Abs(v - ClockText.FontSize) > 0.01)
        {
            ClockText.FontSize = v;
            _cfg.FontSize = v;
            SaveConfig();
        }
    }

    private void PickColor()
    {
        var rgb = ColorDialog.Show(_cfg.RgbColor, this);
        if (rgb != null)
        {
            _cfg.RgbColor = rgb;
            ClockText.Foreground = new SolidColorBrush(ToColor(rgb));
            SaveConfig();
        }
    }

    private void ChangeOpacity(double delta)
    {
        _cfg.Opacity = Math.Clamp(Math.Round(_cfg.Opacity + delta, 2), 0.1, 1.0);
        Opacity = _cfg.Opacity;
        SaveConfig();
    }

    private void SetOpacity(double value)
    {
        _cfg.Opacity = Math.Clamp(value, 0.1, 1.0);
        Opacity = _cfg.Opacity;
        SaveConfig();
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
            return;
        }
        if (e.Key == Key.OemPlus || e.Key == Key.Add) ChangeFont(1, 4);
        if (e.Key == Key.OemMinus || e.Key == Key.Subtract) ChangeFont(-1, 4);
    }

    // ------------------------------------------------------------------ //
    // 配置保存 + 热加载
    // ------------------------------------------------------------------ //
    private void SaveConfig()
    {
        try
        {
            _cfg.Position = new[] { (int)Math.Round(Left), (int)Math.Round(Top) };
            File.WriteAllText(_configPath, _cfg.ToJson());
        }
        catch
        {
        }
    }

    private void StartWatcher()
    {
        if (!_cfg.WatchConfig) return;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Math.Max(100, _cfg.WatchMs)) };
        timer.Tick += (_, _) =>
        {
            if (DateTime.Now - _lastWatch < TimeSpan.FromMilliseconds(_cfg.WatchMs)) return;
            _lastWatch = DateTime.Now;
            try
            {
                var cfg = ClockConfig.Load(_configPath);
                if (Math.Abs(cfg.FontSize - ClockText.FontSize) > 0.01)
                {
                    ClockText.FontSize = Math.Clamp(cfg.FontSize, cfg.MinFontSize, cfg.MaxFontSize);
                }
                var color = ToColor(cfg.RgbColor);
                if (ClockText.Foreground is SolidColorBrush b && b.Color != color)
                {
                    ClockText.Foreground = new SolidColorBrush(color);
                }
                if (Math.Abs(cfg.Opacity - Opacity) > 0.001)
                {
                    Opacity = Math.Clamp(cfg.Opacity, 0.1, 1.0);
                }
            }
            catch
            {
            }
        };
        timer.Start();
    }
}
