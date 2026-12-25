using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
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
    private MediaWatcher? _media;
    private MediaInfo _mediaInfo = new();
    private bool _mediaInitialized;
    private bool _suppressVolumeEvent;
    private DateTime _lastMediaPoll = DateTime.MinValue;
    private DateTime _lastMediaUI = DateTime.MinValue;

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
            StartMedia();
        };

        Loaded += (_, _) => UpdateClock(force: true);

        // 退出前保存窗口位置和大小
        Closing += (_, _) => SaveConfig();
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
        // 下限提高到能完整显示“时间 + 标题 + ⏮▶⏭ + 音量条”
        MinWidth = Math.Max(80, Math.Max(_cfg.MinWindowWidth, 260));
        MinHeight = Math.Max(60, Math.Max(_cfg.MinWindowHeight, 150));
        // 恢复上次退出前的窗口大小；没有记录就用默认值（并按最小尺寸约束）
        if (_cfg.WindowSize is { Length: 2 })
        {
            Width = Math.Max(MinWidth, _cfg.WindowSize[0]);
            Height = Math.Max(MinHeight, _cfg.WindowSize[1]);
        }
        else
        {
            Width = Math.Max(MinWidth, 260);
            Height = Math.Max(MinHeight, 150);
        }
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
            // 渐变底板（上亮下暗）沿用配置里的 hover_bg 色
            var bg = ToColor(_cfg.HoverBg);
            var a0 = (byte)Math.Clamp(_cfg.HoverBgAlpha * 255, 0, 255);
            var top = Color.FromArgb(a0, bg.R, bg.G, bg.B);
            var bottom = Color.FromArgb((byte)(a0 * 0.82), bg.R, bg.G, bg.B);
            var brush = new LinearGradientBrush(top, bottom, 90);
            HoverCard.Background = brush;
            HoverCard.Opacity = 1;
            MediaPanel.Visibility = _cfg.ShowMedia
                ? Visibility.Visible
                : Visibility.Collapsed;
            MediaDivider.Visibility = _cfg.ShowMedia
                ? Visibility.Visible
                : Visibility.Collapsed;
            CloseButton.Visibility = Visibility.Visible;
            if (_cfg.ShowMedia)
            {
                UpdateMediaUi(force: true);
            }
        }
        else
        {
            HoverCard.Opacity = 0;
            MediaPanel.Visibility = Visibility.Collapsed;
            MediaDivider.Visibility = Visibility.Collapsed;
            CloseButton.Visibility = Visibility.Collapsed;
            StopMarquee();
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    // ------------------------------------------------------------------ //
    // 后台音频（SMTC 会话）：标题/歌手 + 播放暂停 + 系统主音量
    // ------------------------------------------------------------------ //
    private void StartMedia()
    {
        if (!_cfg.ShowMedia) return;
        _media = new MediaWatcher(_cfg.MediaSources ?? Array.Empty<string>());
        _ = InitMediaAsync();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        timer.Tick += (_, _) =>
        {
            if (DateTime.Now - _lastMediaPoll <
                TimeSpan.FromMilliseconds(Math.Max(200, _cfg.MediaRefreshMs))) return;
            _lastMediaPoll = DateTime.Now;
            _ = PollMediaAsync();
        };
        timer.Start();
        UpdateVolumeUi();
    }

    private async Task InitMediaAsync()
    {
        try
        {
            if (_media != null)
                _mediaInitialized = await _media.InitializeAsync();
        }
        catch
        {
            _mediaInitialized = false;
        }
        await PollMediaAsync();
    }

    private async Task PollMediaAsync()
    {
        if (_media == null || !_cfg.ShowMedia) return;
        try
        {
            var info = await _media.ReadAsync();
            _mediaInfo = info;
            UpdateMediaUi();
        }
        catch
        {
        }
    }

    private void UpdateMediaUi(bool force = false)
    {
        if (!_cfg.ShowMedia) return;
        if (!force && DateTime.Now - _lastMediaUI < TimeSpan.FromMilliseconds(80)) return;
        _lastMediaUI = DateTime.Now;

        var info = _mediaInfo;
        if (!info.HasSession)
        {
            SetMediaText("无播放");
            PlayPauseButton.Content = "▶";
        }
        else
        {
            SetMediaText(BuildMediaText(info));
            PlayPauseButton.Content = info.IsPlaying ? "⏸" : "▶";
        }
    }

    /// <summary>按配置拼出要显示的文本：歌名 / 歌手 / 歌名 - 歌手。</summary>
    private string BuildMediaText(MediaInfo info)
    {
        var field = (_cfg.MediaShowField ?? "title").Trim().ToLowerInvariant();
        var title = info.Title?.Trim() ?? "";
        var artist = info.Artist?.Trim() ?? "";
        string text;
        if (field == "artist")
            text = string.IsNullOrWhiteSpace(artist) ? title : artist;
        else if (field == "both" || field == "all")
            text = string.IsNullOrWhiteSpace(title)
                ? artist
                : string.IsNullOrWhiteSpace(artist)
                    ? title
                    : $"{title} - {artist}";
        else
            text = string.IsNullOrWhiteSpace(title) ? artist : title;
        if (string.IsNullOrWhiteSpace(text)) text = "未知音频";
        return text;
    }

    /// <summary>设置媒体标题；超出宽度且开启滚动时做跑马灯滚动。</summary>
    private void SetMediaText(string text)
    {
        // 文本没变就不要重建动画（否则每次轮询（1 秒）都会重置滚动位置，看起来像卡顿/闪烁）。
        // 但如果动画当前没在跑（比如鼠标移出时被 StopMarquee 停掉），必须重建，否则文字停在原地不动/不可见。
        var textChanged = !string.Equals(_mediaText, text, StringComparison.Ordinal);
        var sizeChanged = MediaTitleBox.ActualWidth != _lastBoxW;
        var animationAlive = _marqueeAnim != null;
        if (!textChanged && !sizeChanged && _mediaText.Length > 0 && (MediaTitle.Text == text) && animationAlive)
            return;
        _mediaText = text;
        _lastBoxW = MediaTitleBox.ActualWidth;
        MediaTitle.Text = text;

        MediaTitleBox.ClipToBounds = true;
        // 用固定宽度测量文本（不受 Canvas 约束），这样超长文本能算出真实宽度
        MediaTitle.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var textW = MediaTitle.DesiredSize.Width;
        var boxW = Math.Max(60, MediaTitleBox.ActualWidth > 0 ? MediaTitleBox.ActualWidth : 200);

        if (_cfg.MediaScroll && textW > boxW + 1)
        {
            // 跑马灯：文本从右向左循环滚动（用主时间线动画驱动 Canvas.Left，避免 Storyboard 定位问题）
            MediaTitleCanvas.Width = boxW;
            StartMarquee(textW, boxW);
        }
        else
        {
            StopMarquee();
            MediaTitleCanvas.Width = boxW;
            Canvas.SetLeft(MediaTitle, (boxW - textW) / 2);
        }
    }

    private string _mediaText = "";
    private double _lastBoxW = -1;
    private DoubleAnimation? _marqueeAnim;

    private void StartMarquee(double textW, double boxW)
    {
        StopMarquee();

        var anim = new DoubleAnimation
        {
            From = boxW,
            To = -textW,
            Duration = new Duration(TimeSpan.FromSeconds((boxW + textW) / Math.Max(8, _cfg.MediaScrollSpeed))),
            RepeatBehavior = RepeatBehavior.Forever,
        };
        // 用动画驱动 Canvas.Left（自动化属性），不需要 Storyboard
        _lastStartX = boxW;
        Canvas.SetLeft(MediaTitle, boxW);
        _marqueeAnim = anim;
        MediaTitle.BeginAnimation(Canvas.LeftProperty, anim);
    }

    private void StopMarquee()
    {
        _marqueeAnim = null;
        MediaTitle.BeginAnimation(Canvas.LeftProperty, null);
        // 停掉动画后 Canvas.Left 会停在动画最后一帧（负值，文字已在可见区外）。
        // 复位到起点，避免下次悬停时文字停在屏幕外看不见。
        Canvas.SetLeft(MediaTitle, _lastStartX);
    }

    private double _lastStartX;

    private void PlayPauseButton_Click(object sender, RoutedEventArgs e)
    {
        if (_media == null) return;
        _ = TogglePlayPauseAsync();
    }

    private void PrevButton_Click(object sender, RoutedEventArgs e)
    {
        if (_media == null) return;
        _ = SkipAsync(prev: true);
    }

    private void NextButton_Click(object sender, RoutedEventArgs e)
    {
        if (_media == null) return;
        _ = SkipAsync(prev: false);
    }

    private async Task SkipAsync(bool prev)
    {
        try
        {
            if (_media != null)
            {
                if (prev) await _media.SkipPreviousAsync();
                else await _media.SkipNextAsync();
            }
        }
        catch
        {
        }
        await PollMediaAsync();
    }

    private async Task TogglePlayPauseAsync()
    {
        try
        {
            if (_media != null)
                await _media.TogglePlayPauseAsync();
        }
        catch
        {
        }
        await PollMediaAsync();
    }

    private void UpdateVolumeUi()
    {
        if (_suppressVolumeEvent) return;
        _suppressVolumeEvent = true;
        try
        {
            VolumeSlider.Value = MediaWatcher.GetMasterVolume();
        }
        finally
        {
            _suppressVolumeEvent = false;
        }
    }

    private void VolumeSlider_ValueChanged(
        object sender, System.Windows.RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressVolumeEvent) return;
        if (VolumeSlider == null) return;
        MediaWatcher.SetMasterVolume((float)VolumeSlider.Value);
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

        var minW = Math.Max(80, Math.Max(_cfg.MinWindowWidth, 260));
        var minH = Math.Max(60, Math.Max(_cfg.MinWindowHeight, 150));
        if (_resizeEdges.Contains('e')) nw = Math.Max(minW, _resizeStartRect.Width + dx);
        if (_resizeEdges.Contains('s')) nh = Math.Max(minH, _resizeStartRect.Height + dy);
        if (_resizeEdges.Contains('w'))
        {
            nw = Math.Max(minW, _resizeStartRect.Width - dx);
            nx = _resizeStartRect.X + (_resizeStartRect.Width - nw);
        }
        if (_resizeEdges.Contains('n'))
        {
            nh = Math.Max(minH, _resizeStartRect.Height - dy);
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
            // 缩放结束后记录当前窗口大小，退出后可恢复
            SaveConfig();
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
        menu.Items.Add(MenuItem("音频源…", (_, _) => EditMediaSources()));
        menu.Items.Add(MenuItem(
            _cfg.ShowMedia ? "✓ 显示播放信息" : "显示播放信息",
            (_, _) => ToggleShowMedia()));
        menu.Items.Add(new Separator());
        menu.Items.Add(MenuItem("退出", (_, _) => Close()));
        menu.IsOpen = true;
        e.Handled = true;
    }

    private static MenuItem MenuItem(string header, RoutedEventHandler handler)
    {
        var item = new MenuItem { Header = header };
        item.Click += handler;
        return item;
    }

    /// <summary>弹出输入框编辑音频源关键字（逗号分隔），保存后重建监听。</summary>
    private void EditMediaSources()
    {
        var current = string.Join(", ", _cfg.MediaSources ?? Array.Empty<string>());
        var value = TextInputDialog.Show(
            "音频源", "播放器关键字（逗号分隔，空=全部）：", current, this);
        if (value == null) return;
        _cfg.MediaSources = value
            .Split(new[] { ',', '，', ';', '；', ' ' },
                StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Trim())
            .Where(s => s.Length > 0)
            .ToArray();
        SaveConfig();
        RestartMedia();
    }

    /// <summary>切换是否显示后台播放信息。</summary>
    private void ToggleShowMedia()
    {
        _cfg.ShowMedia = !_cfg.ShowMedia;
        SaveConfig();
        ToggleShowMediaState();
    }

    /// <summary>按当前 _cfg.ShowMedia 应用显示/监听状态（菜单点击和配置热加载共用）。</summary>
    private void ToggleShowMediaState()
    {
        MediaPanel.Visibility = _cfg.ShowMedia && _hovered
            ? Visibility.Visible
            : Visibility.Collapsed;
        MediaDivider.Visibility = _cfg.ShowMedia && _hovered
            ? Visibility.Visible
            : Visibility.Collapsed;
        if (_cfg.ShowMedia)
        {
            if (_media == null) StartMedia();
            else RestartMedia();
        }
        else
        {
            _media = null;
            StopMarquee();
        }
    }

    private void RestartMedia()
    {
        _media = null;
        _mediaInitialized = false;
        _mediaInfo = new MediaInfo();
        if (_cfg.ShowMedia) StartMedia();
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
            _cfg.WindowSize = new[] { (int)Math.Round(Width), (int)Math.Round(Height) };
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

                // 字体 / 字号 / 颜色 / 透明度
                if (Math.Abs(cfg.FontSize - ClockText.FontSize) > 0.01)
                {
                    ClockText.FontSize = Math.Clamp(cfg.FontSize, cfg.MinFontSize, cfg.MaxFontSize);
                    _cfg.FontSize = cfg.FontSize;
                }
                if (!string.Equals(cfg.FontFamily, _cfg.FontFamily, StringComparison.Ordinal)
                    || cfg.Bold != _cfg.Bold)
                {
                    _cfg.FontFamily = cfg.FontFamily;
                    _cfg.Bold = cfg.Bold;
                    ClockText.FontFamily = new FontFamily(cfg.FontFamily);
                    ClockText.FontWeight = cfg.Bold ? FontWeights.Bold : FontWeights.Normal;
                }
                var color = ToColor(cfg.RgbColor);
                if (ClockText.Foreground is SolidColorBrush b && b.Color != color)
                {
                    ClockText.Foreground = new SolidColorBrush(color);
                    _cfg.RgbColor = cfg.RgbColor;
                }
                if (Math.Abs(cfg.Opacity - Opacity) > 0.001)
                {
                    Opacity = Math.Clamp(cfg.Opacity, 0.1, 1.0);
                    _cfg.Opacity = cfg.Opacity;
                }

                // 置顶
                if (cfg.Topmost != _cfg.Topmost)
                {
                    _cfg.Topmost = cfg.Topmost;
                    Topmost = cfg.Topmost;
                }

                // 窗口最小尺寸
                if (cfg.MinWindowWidth != _cfg.MinWindowWidth || cfg.MinWindowHeight != _cfg.MinWindowHeight)
                {
                    _cfg.MinWindowWidth = cfg.MinWindowWidth;
                    _cfg.MinWindowHeight = cfg.MinWindowHeight;
                    MinWidth = Math.Max(80, Math.Max(cfg.MinWindowWidth, 260));
                    MinHeight = Math.Max(60, Math.Max(cfg.MinWindowHeight, 150));
                }

                // 悬停效果 / 底板颜色
                if (cfg.HoverEffect != _cfg.HoverEffect
                    || cfg.HoverBgAlpha != _cfg.HoverBgAlpha
                    || !RgbEquals(cfg.HoverBg, _cfg.HoverBg))
                {
                    _cfg.HoverEffect = cfg.HoverEffect;
                    _cfg.HoverBg = cfg.HoverBg;
                    _cfg.HoverBgAlpha = cfg.HoverBgAlpha;
                    ApplyHoverVisual();
                }

                // 后台音频相关
                if (cfg.ShowMedia != _cfg.ShowMedia)
                {
                    _cfg.ShowMedia = cfg.ShowMedia;
                    ToggleShowMediaState();
                }
                if (!string.Equals(cfg.MediaShowField, _cfg.MediaShowField, StringComparison.OrdinalIgnoreCase))
                {
                    _cfg.MediaShowField = cfg.MediaShowField;
                    UpdateMediaUi(force: true);
                }
                if (cfg.MediaRefreshMs != _cfg.MediaRefreshMs)
                {
                    _cfg.MediaRefreshMs = cfg.MediaRefreshMs;
                }
                if (cfg.MediaScroll != _cfg.MediaScroll
                    || Math.Abs(cfg.MediaScrollSpeed - _cfg.MediaScrollSpeed) > 0.01)
                {
                    _cfg.MediaScroll = cfg.MediaScroll;
                    _cfg.MediaScrollSpeed = cfg.MediaScrollSpeed;
                    UpdateMediaUi(force: true);
                }
                if (!StringArrayEquals(cfg.MediaSources, _cfg.MediaSources))
                {
                    _cfg.MediaSources = cfg.MediaSources;
                    _media?.SetSources(_cfg.MediaSources ?? Array.Empty<string>());
                }
            }
            catch
            {
            }
        };
        timer.Start();
    }

    private static bool RgbEquals(int[] a, int[] b)
    {
        if (a.Length != b.Length) return false;
        for (var i = 0; i < a.Length; i++)
            if (a[i] != b[i]) return false;
        return true;
    }

    private static bool StringArrayEquals(string[]? a, string[]? b)
    {
        var x = a ?? Array.Empty<string>();
        var y = b ?? Array.Empty<string>();
        if (x.Length != y.Length) return false;
        for (var i = 0; i < x.Length; i++)
            if (!string.Equals(x[i], y[i], StringComparison.OrdinalIgnoreCase)) return false;
        return true;
    }
}
