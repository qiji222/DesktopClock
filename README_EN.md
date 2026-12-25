# DesktopClock

A transparent desktop clock for Windows (C# / WPF): frameless, fully transparent background, always on top. Hover the mouse to reveal a card with the clock and background music info; drag to move, drag edges to resize, and control playback.

- Platform: Windows 10 / Windows 11
- Framework: .NET 10 (WPF), Windows 10 19041+ (uses WinRT `SystemMediaTransportControls`)
- License: see `LICENSE` in the repository root
- Chinese version: [README.md](README.md)

## Features

### Clock

- **Fully transparent / frameless**: only the time is visible; everything else is transparent
- **Always on top**: stays above normal windows and browser full-screen (exclusive full-screen games are not coverable)
- **No taskbar icon**
- **Tabular digits**: fixed digit width, so the time does not jitter
- **Second-aligned refresh**: the timer fires on second boundaries; idle cost is negligible

### Interaction

| Action | Effect |
|---|---|
| Left drag | Move the window (anywhere on screen) |
| Hover edges / corners | Resize cursor appears; drag to resize (font scales proportionally) |
| Mouse wheel | Increase / decrease font size |
| Right click | Menu (font size, color, opacity, audio sources, show media, exit) |
| `Esc` | Quit |

### Hover & appearance

- Mouse enters the window: a **rounded card** appears (gradient background + faint border + soft shadow)
- Mouse leaves: immediately back to fully transparent
- A faint divider separates the clock and the media area
- Color, font size, font family, opacity and hover background color are all configurable and applied **on save** (hot reload)
- A **close ✕** button appears in the top-right corner while hovering

### Background audio (optional)

- Reads the current session via Windows media transport controls (SMTC) — by default Chrome / Edge / NetEase Cloud Music
- The hover card shows:
  - **Playback state** (▶ / ⏸)
  - **Audio title** (title / artist / "title - artist", configurable)
  - **Previous / Play-Pause / Next** buttons
  - **Volume slider** (system master volume)
- Long titles scroll automatically as a marquee; the speed is configurable
- Shows "无播放" (no playback) when nothing is playing

## Preview

**Mouse not over the window** (fully transparent, only the time):

![Transparent state](docs/images/preview-transparent.png)

**Mouse over the window** (dark rounded card + media info and controls):

![Hover state](docs/images/preview-hover.png)

## Requirements

- Windows 10 (19041+) or Windows 11
- [.NET SDK](https://dotnet.microsoft.com/download) (the project targets `net10.0-windows10.0.19041.0`)

## Build & run

```powershell
cd desktop_clock_cs\DesktopClock
dotnet build -c Release
dotnet run -c Release
```

The executable is produced at:

```
DesktopClock\bin\Release\net10.0-windows10.0.19041.0\DesktopClock.exe
```

### In VS Code

1. Open the `desktop_clock_cs` folder;
2. Install the C# Dev Kit extension;
3. `Ctrl+Shift+B` to build, `F5` to run.

## Configuration

The program reads and writes `desktop_clock_cs/DesktopClock/clock_config.json` (the **project root**, not the `bin` folder).
Changes take effect when saved (controlled by `watch_config`); all fields support hot reload.

### Clock

| Key | Type | Default | Description |
|---|---|---|---|
| `format` | string | `%H:%M` | Time format: `%H:%M` (24h), `%I:%M %p` (12h), `%H:%M:%S` (with seconds) |
| `font_family` | string | `Segoe UI` | Font family |
| `font_size` | double | 48 | Font size (points) |
| `bold` | bool | true | Bold text |
| `rgb_color` | int[3] | `[0,255,156]` | Text color RGB (0–255) |
| `position` | int[2] / null | null | Window position `[x,y]`; null = centered |
| `topmost` | bool | true | Always on top |
| `opacity` | double | 1.0 | Overall opacity 0.1–1.0 |
| `click_through` | bool | false | Mouse passes through (no drag/menu; display only) |
| `min_window_width` / `min_window_height` | int | 260 / 150 | Minimum window size (keeps clock and controls visible) |
| `window_size` | int[2] / null | null | Last window size; saved and restored automatically |
| `min_font_size` / `max_font_size` | double | 8 / 400 | Font size limits for wheel/zoom |

### Hover / resize

| Key | Type | Default | Description |
|---|---|---|---|
| `hover_effect` | bool | true | Show the card background while hovering |
| `hover_bg` | int[3] | `[16,16,16]` | Background color RGB |
| `hover_bg_alpha` | double | 0.78 | Background opacity |
| `hover_resize` | bool | true | Allow resizing by dragging edges while hovering |
| `resize_handle` | int | 9 | Width of the resizable edge area (px) |
| `resize_sensitivity` | double | 0.6 | Resize sensitivity (1.0 = 1:1) |
| `hover_delay_ms` | int | 0 | Delay before restoring transparency after leaving (0 = immediate) |

### Background audio

| Key | Type | Default | Description |
|---|---|---|---|
| `show_media` | bool | true | Show background audio info (also controls the watcher) |
| `media_sources` | string[] | `["chrome","msedge"]` | Session source keywords (case-insensitive substring match; empty = all). Order = priority |
| `media_show_field` | string | `title` | Field to show: `title` / `artist` / `both` ("title - artist") |
| `media_scroll` | bool | true | Scroll the title when it is wider than the card (marquee) |
| `media_scroll_speed` | double | 40 | Scroll speed (px/s); higher is faster |
| `media_refresh_ms` | int | 1000 | Media poll interval (ms) |

### Other

| Key | Type | Default | Description |
|---|---|---|---|
| `watch_config` | bool | true | Config hot-reload switch |
| `watch_ms` | int | 500 | Config check interval (ms) |
| `fullscreen_overlay` | bool | true | Try to stay above full-screen windows |
| `enhanced_overlay` / `overlay_priority` | bool | true | Extra full-screen overlay switches |

### Example

```json
{
  "format": "%H:%M",
  "font_size": 48,
  "rgb_color": [0, 255, 156],
  "opacity": 1.0,
  "hover_effect": true,
  "hover_bg": [16, 16, 16],
  "hover_bg_alpha": 0.78,
  "show_media": true,
  "media_sources": ["chrome", "msedge"],
  "media_show_field": "both",
  "media_scroll": true,
  "media_scroll_speed": 40,
  "min_window_width": 260,
  "min_window_height": 150
}
```

### How to fill `media_sources`

Entries are keywords matched against the player session's **AppUserModelId** (case-insensitive substring):

| Player | Example keyword |
|---|---|
| Chrome (web video/music) | `chrome` |
| Edge (web) | `msedge` / `edge` |
| NetEase Cloud Music | `cloudmusic` |
| Spotify | `spotify` |
| QQ Music | `qqmusic` |
| PotPlayer | `potplayer` |

If you don't know a player's ID, set `media_sources` to an empty array `[]`; all sessions are matched, and the title shown on the card tells you whether it works.

## Context menu

```
放大字号            (Increase font size)
缩小字号            (Decrease font size)
输入字号…           (Enter font size…)
────────
选择颜色…           (Choose color…)
────────
更透明  -           (More transparent)
更不透明 +          (Less transparent)
不透明度 100%       (Opacity 100%)
────────
音频源…             (Audio sources… — edit media_sources, comma separated)
✓ 显示播放信息      (Show media — toggle show_media)
────────
退出                (Exit)
```

## Project layout

```text
desktop_clock_cs/
├── README.md            (Chinese)
├── README_EN.md         (English)
├── LICENSE
├── .gitignore
├── .vscode/             tasks.json / settings.json
└── DesktopClock/
    ├── DesktopClock.csproj
    ├── App.xaml / App.xaml.cs          Startup: locate config, create window
    ├── MainWindow.xaml                 UI: transparent window, hover card, media controls
    ├── MainWindow.xaml.cs              Interaction: drag/resize/menu/hot reload/media UI
    ├── MediaWatcher.cs                 SMTC session reading + playback control + master volume
    ├── ClockConfig.cs                  Config model and JSON I/O
    ├── Native.cs                       Win32 interop declarations
    ├── ColorDialog.cs                  RGB color picker dialog
    ├── NumberInputDialog.cs            Numeric input dialog (font size)
    ├── TextInputDialog.cs              Text input dialog (audio sources)
    └── clock_config.json               Configuration file
```

## Implementation notes

- Window: `WindowStyle="None"` + `AllowsTransparency="True"` + `Background="Transparent"`
- No taskbar icon: `ShowInTaskbar="False"` + `WS_EX_TOOLWINDOW`
- Topmost: `Topmost` + `SetWindowPos(HWND_TOPMOST)`
- Remove system border/corner/shadow: `DwmSetWindowAttribute` (`DWMWA_BORDER_COLOR`, etc.)
- Second-aligned refresh: `DispatcherTimer` computes milliseconds to the next second
- Media: `GlobalSystemMediaTransportControlsSessionManager` (WinRT); polls
  `TryGetMediaPropertiesAsync()` for title/artist, and uses `TryTogglePlayPauseAsync()` /
  `TrySkipNextAsync()` / `TrySkipPreviousAsync()` for control
- Volume: Core Audio `IAudioEndpointVolume` (system master volume)
- Marquee: `DoubleAnimation` on `Canvas.Left`; the animation is not rebuilt when the text is unchanged

## Known limitations

- **Exclusive full-screen** games cannot be covered by a normal window (use borderless full-screen)
- Web playback (e.g. YouTube) shares the browser's audio session; the slider changes the **system master volume**
- Players that do not register an SMTC session are not shown ("无播放" is displayed)
- Keyboard shortcuts (Esc / wheel excepted) only work after the window has been clicked once

## License

MIT License
