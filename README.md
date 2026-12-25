# DesktopClock

一个 Windows 桌面透明时钟（C# / WPF）：无边框、背景完全透明、始终置顶；鼠标悬停时显示卡片背景与后台音乐信息，可拖拽缩放、可控制播放。

- 平台：Windows 10 / Windows 11
- 框架：.NET 10（WPF），Windows 10 19041+（使用 WinRT `SystemMediaTransportControls`）
- 许可证：见仓库根目录 `LICENSE`

## 功能特性

### 时钟

- **完全透明 / 无边框**：窗口只有时间文字，其余区域彻底透明
- **始终置顶**：可覆盖在普通窗口、浏览器全屏之上（独占全屏游戏无法覆盖）
- **不占任务栏图标**
- **等宽数字**：数字宽度固定，时间变化时不会左右跳动
- **整秒对齐刷新**：定时器对齐到整秒边界，空载几乎不占资源

### 交互

| 操作 | 效果 |
|---|---|
| 左键拖动 | 移动窗口（可拖到任意位置） |
| 悬停边缘 / 四角 | 出现缩放光标，拖拽调整窗口大小（字号等比缩放） |
| 滚轮 | 放大 / 缩小字号 |
| 右键 | 打开菜单（字号、颜色、透明度、音频源、显示播放信息、退出） |
| `Esc` | 退出 |

### 悬停与外观

- 鼠标移入窗口区域：显示**圆角卡片**（渐变底板 + 淡描边 + 柔和投影）
- 鼠标移出：**立即**恢复全透明
- 时间与媒体区之间有淡色分隔线
- 颜色、字号、字体、透明度、悬停背景色均可配置，**保存即生效**（热加载）

### 后台音频（可选）

- 通过 Windows 的媒体传输控制（SMTC）读取**当前会话**（默认 Chrome / Edge / 网易云）
- 悬停卡片中显示：
  - **播放状态**（▶ / ⏸）
  - **音频标题**（歌名 / 歌手 / 歌名 - 歌手，可配置）
  - **上一曲 / 播放暂停 / 下一曲** 按钮
  - **音量滑块**（系统主音量）
- 标题过长时自动**跑马灯滚动**，速度可配置
- 没有播放时显示“无播放”

## 界面预览

```text
        鼠标不在窗口上                鼠标悬停在窗口上
        ┌──────────┐              ┌──────────────────┐
        │  21:30   │   （透明）    │      21:30       │
        └──────────┘              │ ───────────────── │
                                  │  Title - Artist  │
                                  │  ⏮  ▶  ⏭  🔊 ─── │
                                  └──────────────────┘
```

## 环境要求

- Windows 10（19041+）或 Windows 11
- [.NET SDK](https://dotnet.microsoft.com/download)（本项目目标 `net10.0-windows10.0.19041.0`）

## 构建与运行

```powershell
cd desktop_clock_cs\DesktopClock
dotnet build -c Release
dotnet run -c Release
```

生成的可执行文件位于：

```
DesktopClock\bin\Release\net10.0-windows10.0.19041.0\DesktopClock.exe
```

### 在 VS Code 中

1. 打开 `desktop_clock_cs` 文件夹；
2. 安装 C# Dev Kit 扩展；
3. `Ctrl+Shift+B` 构建，`F5` 运行。

## 配置文件

程序读取并写回 **项目根目录** 的 `desktop_clock_cs/DesktopClock/clock_config.json`（不是 `bin` 目录）。
修改后保存即生效（由 `watch_config` 控制），所有字段都支持热加载。

### 时钟

| 键 | 类型 | 默认 | 说明 |
|---|---|---|---|
| `format` | string | `%H:%M` | 时间格式：`%H:%M`（24 小时）、`%I:%M %p`（12 小时）、`%H:%M:%S`（带秒） |
| `font_family` | string | `Segoe UI` | 字体名称 |
| `font_size` | double | 48 | 字号（磅），越大字越大 |
| `bold` | bool | true | 是否加粗 |
| `rgb_color` | int[3] | `[0,255,156]` | 文字颜色 RGB（0~255） |
| `position` | int[2] / null | null | 窗口位置 `[x,y]`，null 表示居中 |
| `topmost` | bool | true | 始终置顶 |
| `opacity` | double | 1.0 | 整体不透明度 0.1~1.0 |
| `click_through` | bool | false | 鼠标穿透（无法拖动/右键，仅展示） |
| `min_window_width` / `min_window_height` | int | 260 / 150 | 窗口最小尺寸（至少能显示时间与播放控件） |
| `window_size` | int[2] / null | null | 上次退出前的窗口大小，自动记录与恢复 |
| `min_font_size` / `max_font_size` | double | 8 / 400 | 字号缩放上下限 |

### 悬停 / 缩放

| 键 | 类型 | 默认 | 说明 |
|---|---|---|---|
| `hover_effect` | bool | true | 悬停时是否显示底板 |
| `hover_bg` | int[3] | `[16,16,16]` | 底板颜色 RGB |
| `hover_bg_alpha` | double | 0.78 | 底板不透明度 |
| `hover_resize` | bool | true | 悬停时是否允许拖拽边缘缩放 |
| `resize_handle` | int | 9 | 可拖拽边缘宽度（像素） |
| `resize_sensitivity` | double | 0.6 | 缩放灵敏度，1.0 为 1:1 |
| `hover_delay_ms` | int | 0 | 鼠标移出后恢复透明的延时（0 立即） |

### 后台音频

| 键 | 类型 | 默认 | 说明 |
|---|---|---|---|
| `show_media` | bool | true | 是否显示后台音频信息（也控制监听开关） |
| `media_sources` | string[] | `["chrome","msedge"]` | 会话源关键字（不区分大小写，包含匹配；空数组=全部） |
| `media_show_field` | string | `title` | 显示字段：`title` 歌名 / `artist` 歌手 / `both` 歌名 - 歌手 |
| `media_scroll` | bool | true | 标题超宽时是否滚动显示（跑马灯） |
| `media_scroll_speed` | double | 40 | 滚动速度（像素/秒），越大越快 |
| `media_refresh_ms` | int | 1000 | 读取媒体信息的间隔（毫秒） |

### 其它

| 键 | 类型 | 默认 | 说明 |
|---|---|---|---|
| `watch_config` | bool | true | 配置文件热加载开关 |
| `watch_ms` | int | 500 | 检查配置改动的间隔（毫秒） |
| `fullscreen_overlay` | bool | true | 尝试在全屏程序之上显示 |
| `enhanced_overlay` / `overlay_priority` | bool | true | 全屏叠加的增强开关 |

### 常见配置示例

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

### 音频源怎么填

`media_sources` 里填的是播放器会话的 **AppUserModelId** 关键字（不区分大小写，子串匹配）：

| 播放器 | 关键字示例 |
|---|---|
| Chrome（网页视频/音乐） | `chrome` |
| Edge（网页） | `msedge` / `edge` |
| 网易云音乐 | `cloudmusic` |
| Spotify | `spotify` |
| QQ音乐 | `qqmusic` |
| PotPlayer | `potplayer` |

不知道某个播放器的 ID 时，把 `media_sources` 设为空数组 `[]`，它会匹配所有会话；播放时看卡片里显示的标题即可判断源是否生效。

## 右键菜单

```
放大字号
缩小字号
输入字号…
────────
选择颜色…
────────
更透明  -
更不透明 +
不透明度 100%
────────
音频源…              （编辑 media_sources，逗号分隔）
✓ 显示播放信息         （切换 show_media）
────────
退出
```

## 项目结构

```text
desktop_clock_cs/
├── README.md
├── LICENSE
├── .gitignore
├── .vscode/            tasks.json / settings.json
└── DesktopClock/
    ├── DesktopClock.csproj
    ├── App.xaml / App.xaml.cs          启动：定位配置文件、创建窗口
    ├── MainWindow.xaml                 界面：透明窗口、悬停卡片、媒体控件
    ├── MainWindow.xaml.cs              交互：拖动/缩放/菜单/热加载/媒体 UI
    ├── MediaWatcher.cs                 SMTC 会话读取 + 播放控制 + 系统主音量
    ├── ClockConfig.cs                  配置模型与 JSON 读写
    ├── Native.cs                       Win32 互操作声明
    ├── ColorDialog.cs                  RGB 颜色选择对话框
    ├── NumberInputDialog.cs            数字输入对话框（字号）
    ├── TextInputDialog.cs              文本输入对话框（音频源）
    └── clock_config.json               配置文件
```

## 实现要点

- 窗口：`WindowStyle="None"` + `AllowsTransparency="True"` + `Background="Transparent"`
- 不占任务栏：`ShowInTaskbar="False"` + `WS_EX_TOOLWINDOW`
- 置顶：`Topmost` + `SetWindowPos(HWND_TOPMOST)`
- 去掉系统边框/圆角/阴影：`DwmSetWindowAttribute`（`DWMWA_BORDER_COLOR` 等）
- 整秒刷新：`DispatcherTimer` 按当前毫秒数计算到下一整秒
- 媒体：`GlobalSystemMediaTransportControlsSessionManager`（WinRT），
  轮询 `TryGetMediaPropertiesAsync()` 获取标题/歌手，`TryTogglePlayPauseAsync()` /
  `TrySkipNextAsync()` / `TrySkipPreviousAsync()` 控制播放
- 音量：Core Audio `IAudioEndpointVolume`（系统主音量）
- 滚动：`DoubleAnimation` 驱动 `Canvas.Left`，文本不变时不重建动画

## 已知限制

- **独占全屏**游戏无法被任何普通窗口覆盖（请改用无边框全屏）
- 网页播放（如 YouTube）与浏览器共享音量会话，调的是**系统主音量**
- 没有向系统注册 SMTC 会话的播放器不会显示（此时显示“无播放”）
- 只有第一次在程序里点击后键盘快捷键才生效（Esc / 滚轮除外）

## 许可

MIT License
