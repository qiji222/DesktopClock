using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Windows.Media.Control;

namespace DesktopClock;

/// <summary>当前后台音频的信息。</summary>
public sealed class MediaInfo
{
    public string Title = "";
    public string Artist = "";
    public bool IsPlaying;
    public string Source = "";
    public bool HasSession;
}

/// <summary>
/// 用方式 A（WinRT GlobalSystemMediaTransportControls.SessionManager）读取后台音频，
/// 支持播放/暂停控制；用 Core Audio (IAudioEndpointVolume) 调节系统主音量。
/// </summary>
public sealed class MediaWatcher
{
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private GlobalSystemMediaTransportControlsSession? _session;
    private string[] _sources;

    public MediaWatcher(IEnumerable<string> sources)
    {
        _sources = NormalizeSources(sources);
    }

    private static string[] NormalizeSources(IEnumerable<string> sources)
    {
        return sources.Where(s => !string.IsNullOrWhiteSpace(s))
                      .Select(s => s.Trim().ToLowerInvariant())
                      .ToArray();
    }

    /// <summary>运行中修改过滤源（热加载用），立即生效，不用重启。</summary>
    public void SetSources(IEnumerable<string> sources)
    {
        _sources = NormalizeSources(sources);
    }

    private static async Task<GlobalSystemMediaTransportControlsSessionManager?> GetManagerAsync()
    {
        try
        {
            return await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        }
        catch
        {
            return null;
        }
    }

    /// <summary>初始化会话管理器（异步，失败时静默）。</summary>
    public async Task<bool> InitializeAsync()
    {
        _manager = await GetManagerAsync();
        return _manager != null;
    }

    /// <summary>按来源过滤的会话列表（标题、是否正在播放）。</summary>
    public async Task<MediaInfo> ReadAsync()
    {
        var info = new MediaInfo();
        try
        {
            if (_manager == null)
                _manager = await GetManagerAsync();
            if (_manager == null) return info;

            var sessions = _manager.GetSessions();
            GlobalSystemMediaTransportControlsSession? picked = null;
            var pickedRank = int.MaxValue;
            var pickedPlaying = false;
            foreach (var s in sessions)
            {
                var src = (s.SourceAppUserModelId ?? "").ToLowerInvariant();
                // 找到它在 media_sources 中的位置（越靠前优先级越高）；没匹配到则不参与
                var rank = int.MaxValue;
                for (var i = 0; i < _sources.Length; i++)
                {
                    if (src.Contains(_sources[i]))
                    {
                        rank = i;
                        break;
                    }
                }
                if (_sources.Length > 0 && rank == int.MaxValue)
                    continue;

                var status = s.GetPlaybackInfo().PlaybackStatus;
                var playing = status == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

                // 选择规则：优先“正在播放”；同为播放中或同为未播放时，按 media_sources 顺序
                var better = picked == null
                             || (playing && !pickedPlaying)
                             || (playing == pickedPlaying && rank < pickedRank);
                if (better)
                {
                    picked = s;
                    pickedRank = rank;
                    pickedPlaying = playing;
                }
            }
            if (picked == null) return info;

            _session = picked;
            info.HasSession = true;
            info.Source = picked.SourceAppUserModelId ?? "";
            info.IsPlaying = pickedPlaying;
            var props = await picked.TryGetMediaPropertiesAsync();
            info.Title = props?.Title ?? "";
            info.Artist = props?.Artist ?? "";
        }
        catch
        {
            // 会话随时可能消失，忽略异常
        }
        return info;
    }

    /// <summary>切换当前会话的播放/暂停。</summary>
    public async Task TogglePlayPauseAsync()
    {
        try
        {
            if (_session == null) return;
            await _session.TryTogglePlayPauseAsync();
        }
        catch
        {
        }
    }

    /// <summary>上一曲。</summary>
    public async Task SkipPreviousAsync()
    {
        try
        {
            if (_session == null) return;
            await _session.TrySkipPreviousAsync();
        }
        catch
        {
        }
    }

    /// <summary>下一曲。</summary>
    public async Task SkipNextAsync()
    {
        try
        {
            if (_session == null) return;
            await _session.TrySkipNextAsync();
        }
        catch
        {
        }
    }

    // ------------------------------------------------------------------ //
    // 系统主音量（IAudioEndpointVolume）
    // ------------------------------------------------------------------ //
    public static float GetMasterVolume()
    {
        try
        {
            var vol = GetVolumeControl();
            if (vol == null) return 0;
            vol.GetMasterVolumeLevelScalar(out var level);
            return level;
        }
        catch
        {
            return 0;
        }
    }

    public static bool SetMasterVolume(float level)
    {
        try
        {
            var vol = GetVolumeControl();
            if (vol == null) return false;
            vol.SetMasterVolumeLevelScalar(Math.Clamp(level, 0f, 1f), IntPtr.Zero);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static IAudioEndpointVolume? GetVolumeControl()
    {
        try
        {
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            var hr = enumerator.GetDefaultAudioEndpoint(0 /* eRender */, 1 /* eMultimedia */, out var device);
            if (hr != 0 || device == null) return null;
            var iid = typeof(IAudioEndpointVolume).GUID;
            device.Activate(ref iid, 0x17 /* CLSCTX_ALL */, IntPtr.Zero, out var obj);
            return obj as IAudioEndpointVolume;
        }
        catch
        {
            return null;
        }
    }

    [ComImport]
    [Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumeratorComObject
    {
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    private interface IMMDeviceEnumerator
    {
        int EnumAudioEndpoints(int dataFlow, int stateMask, out object devices);
        int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice endpoint);
        int GetDevice(string id, out IMMDevice device);
        int RegisterEndpointNotificationCallback(IntPtr client);
        int UnregisterEndpointNotificationCallback(IntPtr client);
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    private interface IMMDevice
    {
        int Activate(ref Guid iid, int clsCtx, IntPtr activationParams,
            [MarshalAs(UnmanagedType.IUnknown)] out object iface);
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
    private interface IAudioEndpointVolume
    {
        int RegisterControlChangeNotify(IntPtr notify);
        int UnregisterControlChangeNotify(IntPtr notify);
        int GetChannelCount(out uint count);
        int SetMasterVolumeLevel(float levelDb, Guid ctx);
        int SetMasterVolumeLevelScalar(float level, IntPtr ctx);
        int GetMasterVolumeLevel(out float levelDb);
        int GetMasterVolumeLevelScalar(out float level);
        // 其余方法省略（用不到）
    }
}
