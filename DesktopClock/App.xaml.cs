using System;
using System.IO;
using System.Windows;

namespace DesktopClock;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // 配置文件统一用「项目根目录」下的 clock_config.json（desktop_clock_cs/DesktopClock/），
        // 而不是 exe 所在的 bin 目录，保证只有一份配置。
        // 从项目根或其子目录（如 bin\...）运行都能找到它。
        var cfgPath = ResolveConfigPath();
        if (!File.Exists(cfgPath))
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(cfgPath)!);
                File.WriteAllText(cfgPath, new ClockConfig().ToJson());
            }
            catch
            {
            }
        }
        var window = new MainWindow(ClockConfig.Load(cfgPath), cfgPath);
        MainWindow = window;
        window.Show();
    }

    /// <summary>沿可执行文件目录向上查找项目根（含 DesktopClock.csproj 的目录）。</summary>
    private static string ResolveConfigPath()
    {
        var dir = AppContext.BaseDirectory;
        // 向上找最多 6 层，找到 DesktopClock.csproj 所在目录
        var probe = new DirectoryInfo(dir.TrimEnd(Path.DirectorySeparatorChar));
        for (var i = 0; i < 6 && probe != null; i++)
        {
            if (File.Exists(Path.Combine(probe.FullName, "DesktopClock.csproj")))
                return Path.Combine(probe.FullName, "clock_config.json");
            probe = probe.Parent;
        }
        // 兜底：找不到项目文件就用 exe 同目录
        return Path.Combine(AppContext.BaseDirectory, "clock_config.json");
    }
}
