using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Windows.Media.Control;

namespace ListMediaSources;

/// <summary>
/// 列出当前系统里所有媒体会话（SMTC）的 SourceAppUserModelId，
/// 用来查找播放器在 clock_config.json 的 media_sources 里应该填什么。
/// 用法：dotnet run
/// </summary>
internal static class Program
{
    private static async Task Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        try
        {
            var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var sessions = manager.GetSessions();

            Console.WriteLine($"会话数量: {sessions.Count}");
            Console.WriteLine();

            if (sessions.Count == 0)
            {
                Console.WriteLine("没有任何媒体会话。请先启动一个播放器并开始播放（或暂停）音乐。");
                return;
            }

            for (var i = 0; i < sessions.Count; i++)
            {
                var s = sessions[i];
                var source = s.SourceAppUserModelId ?? "(未知)";
                var status = s.GetPlaybackInfo().PlaybackStatus;
                string title = "";
                string artist = "";
                try
                {
                    var props = await s.TryGetMediaPropertiesAsync();
                    title = props?.Title ?? "";
                    artist = props?.Artist ?? "";
                }
                catch
                {
                }

                Console.WriteLine($"[{i + 1}] SourceAppUserModelId : {source}");
                Console.WriteLine($"    状态               : {status}");
                Console.WriteLine($"    标题               : {title}");
                Console.WriteLine($"    歌手               : {artist}");
                Console.WriteLine();
            }

            Console.WriteLine("把 SourceAppUserModelId 中可识别的关键字（不区分大小写，子串匹配）");
            Console.WriteLine("填入 desktop_clock_cs/DesktopClock/clock_config.json 的 \"MediaSources\" 数组。");
            Console.WriteLine("例如: \"MediaSources\": [\"chrome\", \"msedge\", \"cloudmusic\", \"tencent.qqmusic\"]");
        }
        catch (Exception ex)
        {
            Console.WriteLine("读取媒体会话失败: " + ex.Message);
        }
    }
}
