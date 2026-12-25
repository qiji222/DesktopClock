# DesktopClock

> 一个 Windows 桌面透明时钟（C# / WPF）：无边框、背景完全透明、始终置顶，鼠标悬停时显示背景并可拖拽缩放。

程序源码位于 [`desktop_clock_cs/`](desktop_clock_cs/) 文件夹。

![platform](https://img.shields.io/badge/platform-Windows%2010%2F11-blue)
![framework](https://img.shields.io/badge/.NET-8.0%2B-512BD4)
![license](https://img.shields.io/badge/license-MIT-green)

## 功能特性

- **完全透明**：窗口无边框、无标题栏，背景只有时间文字，其余区域彻底透明
- **始终置顶**：可覆盖在其它窗口 / 浏览器全屏之上
- **不占任务栏**：不会在任务栏出现图标
- **鼠标交互**
  - 左键拖动：移动窗口（可拖到屏幕任意位置）
  - 悬停边缘 / 四角：显示缩放光标，拖拽即可缩放窗口，字号等比缩放
  - 滚轮：缩放字号
  - 右键：打开菜单（放大/缩小字号、换色、透明度、退出）
  - `Esc`：退出
- **悬停背景**：鼠标移入窗口区域时显示深色半透明底板，移出立即恢复透明
- **配置热加载**：修改 `clock_config.json` 并保存后约 0.5 秒自动生效，无需重启
- **对齐整秒**：定时器对齐到整秒边界刷新，空载 CPU 占用极低

## 界面效果

```text
            鼠标不在窗口上                   鼠标悬停在窗口上
              ┌──────────┐                  ┌──────────────┐
              │   21:30  │   （全透明）      │    21:30     │  ← 深色半透明底板
              └──────────┘                  └──────●───────┘  ← 四边/四角可拖拽缩放
```

## 环境要求

- Windows 10 / Windows 11
- [.NET SDK 8.0 或更高](https://dotnet.microsoft.com/download)

## 快速开始

### VS Code（推荐）

1. 用 VS Code 打开 `desktop_clock_cs` 文件夹
2. 安装 **C# Dev Kit** 扩展（或至少 C# 扩展）
3. `Ctrl+Shift+B` 构建，或 `F5` 运行

### 命令行

```powershell
cd desktop_clock_cs\DesktopClock
dotnet build
dotnet run
```

生成的程序在 `DesktopClock\bin\Debug\net10.0-windows\DesktopClock.exe`，双击即可运行。

### 发布单文件

```powershell
dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
```

## 配置文件

配置文件位于 `DesktopClock\clock_config.json`（首次运行会自动生成默认配置）。  
**修改后保存即生效**（由 `watch_config` 控制），无需重启程序。

```json
{
  "format": "%H:%M",
  "font_family": "Segoe UI",
  "font_size": 48,
  "bold": true,
  "rgb_color": [0, 255, 156],
  "position": null,
  "topmost": true,
  "hover_effect": true,
  "hover_bg": [16, 16, 16],
  "hover_bg_alpha": 0.78,
  "hover_resize": true,
  "resize_sensitivity": 0.6,
  "opacity": 1.0,
  "watch_config": true,
  "watch_ms": 500
}
```

### 配置项说明

| 键 | 类型 | 默认值 | 说明 |
|---|---|---|---|
| `format` | string | `%H:%M` | 时间格式：`%H:%M`（24 小时）、`%I:%M %p`（12 小时）、`%H:%M:%S`（带秒） |
| `font_family` | string | `Segoe UI` | 字体名称 |
| `font_size` | number | `48` | 字号（磅），越大字越大 |
| `bold` | bool | `true` | 是否加粗 |
| `rgb_color` | int[3] | `[0,255,156]` | 文字颜色，RGB 三个分量 0~255 |
| `position` | int[2] 或 null | `null` | 窗口位置 `[x, y]`；`null` 表示居中 |
| `topmost` | bool | `true` | 是否始终置顶 |
| `opacity` | number | `1.0` | 整体不透明度 0.1~1.0 |
| `hover_effect` | bool | `true` | 悬停时是否显示深色底板 |
| `hover_bg` | int[3] | `[16,16,16]` | 悬停底板的颜色 |
| `hover_bg_alpha` | number | `0.78` | 悬停底板的透明度 |
| `hover_resize` | bool | `true` | 悬停时是否允许拖拽窗口边缘缩放 |
| `resize_handle` | int | `9` | 边缘/四角可拖拽区域的宽度（像素） |
| `resize_sensitivity` | number | `0.6` | 拖拽缩放灵敏度，1.0 为 1:1 |
| `hover_delay_ms` | int | `0` | 鼠标移出后恢复透明的延时（0 = 立即） |
| `watch_config` | bool | `true` | 配置热加载开关 |
| `watch_ms` | int | `500` | 配置检查间隔（毫秒） |
| `min_font_size` / `max_font_size` | number | `8` / `400` | 字号缩放的上下限 |

## 项目结构

```text
desktop_clock_cs/
├── README.md
├── .gitignore
├── .vscode/
│   ├── tasks.json          # 构建 / 运行任务
│   └── settings.json
└── DesktopClock/
    ├── DesktopClock.csproj # 项目文件（WPF，net10.0-windows）
    ├── App.xaml / App.xaml.cs         # 应用入口：加载配置、创建主窗口
    ├── MainWindow.xaml                # 窗口界面（透明无边框）
    ├── MainWindow.xaml.cs             # 交互逻辑：拖动、缩放、菜单、刷新
    ├── ClockConfig.cs                 # 配置模型 + JSON 读写
    ├── Native.cs                      # Win32 API 互操作声明
    ├── AssemblyInfo.cs
    └── clock_config.json              # 配置文件
```

## 实现要点

- **透明背景**：`WindowStyle="None"` + `AllowsTransparency="True"` + `Background="Transparent"`，窗口只有文字可见
- **不占任务栏**：`ShowInTaskbar="False"` + `WS_EX_TOOLWINDOW`
- **置顶**：`Topmost="True"` + `SetWindowPos(HWND_TOPMOST)`
- **去掉系统边框**：`DwmSetWindowAttribute` 关闭 DWM 绘制的边框 / 圆角 / 阴影，避免文字周围出现矩形轮廓
- **对齐整秒刷新**：`DispatcherTimer` 按当前毫秒数计算到下一整秒的间隔
- **低占用**：只在文本内容变化时更新 UI，空载时无轮询绘制

## 已知限制

- 以 **独占全屏**（Exclusive Fullscreen）方式运行的游戏无法被任何普通窗口覆盖，请把游戏改成“无边框全屏”模式
- “选择颜色”菜单使用预设色循环（WPF 无内置取色器）；如需完整取色器可自行扩展

## 许可

[MIT License](LICENSE) © 2026 Ni
