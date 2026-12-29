# tools

## ListMediaSources — 列出系统里的媒体会话源

用途：找出某个播放器在 `clock_config.json` 的 `media_sources` 里应该填什么关键字。

### 用法

```powershell
cd desktop_clock_cs\tools\ListMediaSources
dotnet run
```

先启动播放器并播放（或暂停）音乐，再运行。示例输出：

```text
会话数量: 2

[1] SourceAppUserModelId : Tencent.QQMusic
    状态               : Playing
    标题               : 某首歌
    歌手               : 某歌手

[2] SourceAppUserModelId : cloudmusic.exe
    状态               : Paused
    标题               : 另一首歌
    歌手               : 另一歌手
```

把显示出来的 `SourceAppUserModelId` 里的**关键字**（不区分大小写，子串匹配）填到
`desktop_clock_cs/DesktopClock/clock_config.json` 的 `media_sources` 数组即可，例如：

```json
"media_sources": ["chrome", "msedge", "cloudmusic", "tencent.qqmusic"]
```

### 提示

- 用 `dotnet run` 就能跑，无需单独安装任何东西（只要有 .NET SDK）；
- 没有会话时输出“没有任何媒体会话”，说明当前没有播放器向系统注册 SMTC 会话，
  或音乐播放器不在播放/暂停状态（停止状态不会注册）；
- 浏览器里播放的视频，会话源通常是 `Chrome` 或 `msedge`。
