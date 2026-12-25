using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace DesktopClock;

/// <summary>时钟配置（对应 clock_config.json）。</summary>
public class ClockConfig
{
    public string Format { get; set; } = "%H:%M";
    public string FontFamily { get; set; } = "Segoe UI";
    public double FontSize { get; set; } = 48;
    public bool Bold { get; set; } = true;

    /// <summary>文字颜色 RGB，0~255。</summary>
    public int[] RgbColor { get; set; } = new[] { 0, 255, 156 };

    /// <summary>窗口位置 [x, y]；null 表示居中。</summary>
    public int[]? Position { get; set; }

    public bool Topmost { get; set; } = true;
    public bool FullscreenOverlay { get; set; } = true;
    public bool KeepCenter { get; set; } = true;
    public bool ClickThrough { get; set; } = false;
    public int EdgeMargin { get; set; } = 0;
    public double MinFontSize { get; set; } = 8;
    public double MaxFontSize { get; set; } = 400;
    public bool WatchConfig { get; set; } = true;
    public int WatchMs { get; set; } = 500;

    /// <summary>整体不透明度 0.1~1.0。</summary>
    public double Opacity { get; set; } = 1.0;

    public bool EnhancedOverlay { get; set; } = true;
    public bool OverlayPriority { get; set; } = true;

    // ---- 悬停显示背景 + 可拖拽缩放 ----
    public bool HoverEffect { get; set; } = true;
    public int[] HoverBg { get; set; } = new[] { 16, 16, 16 };
    public double HoverBgAlpha { get; set; } = 0.78;
    public bool HoverResize { get; set; } = true;
    public int HoverDelayMs { get; set; } = 0;
    public int ResizeHandle { get; set; } = 9;
    public double ResizeSensitivity { get; set; } = 0.6;

    // ---- 后台音频（方式 A：SMTC 会话）----
    /// <summary>总开关：是否显示后台音频功能。</summary>
    public bool ShowMedia { get; set; } = true;

    /// <summary>允许的会话源关键字（不区分大小写，匹配 AppUserModelId）；空=全部。</summary>
    public string[] MediaSources { get; set; } = new[] { "chrome", "msedge" };

    /// <summary>显示字段：title = 歌名，artist = 歌手，both = 歌名 - 歌手。</summary>
    public string MediaShowField { get; set; } = "title";

    /// <summary>文字超出宽度时是否滚动显示。</summary>
    public bool MediaScroll { get; set; } = true;

    /// <summary>滚动速度（像素/秒）。</summary>
    public double MediaScrollSpeed { get; set; } = 40;

    /// <summary>刷新间隔（毫秒）。</summary>
    public int MediaRefreshMs { get; set; } = 1000;

    /// <summary>窗口最小尺寸（像素），保证时间与播放信息都能显示。</summary>
    public int MinWindowWidth { get; set; } = 240;
    public int MinWindowHeight { get; set; } = 140;

    /// <summary>上次窗口大小 [宽, 高]；null 表示使用默认尺寸。</summary>
    public int[]? WindowSize { get; set; } = null;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static ClockConfig Load(string path)
    {
        var cfg = new ClockConfig();
        try
        {
            if (File.Exists(path))
            {
                var json = File.ReadAllText(path);
                var loaded = JsonSerializer.Deserialize<ClockConfig>(json, JsonOpts);
                if (loaded != null) cfg = loaded;
            }
        }
        catch
        {
            // 解析失败就用默认值，不崩溃
        }
        return cfg;
    }

    public string ToJson()
    {
        return JsonSerializer.Serialize(this, JsonOpts) + "\n";
    }
}
