using System;
using System.IO;
using System.Windows;

namespace DesktopClock;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var dir = AppContext.BaseDirectory;
        var cfgPath = Path.Combine(dir, "clock_config.json");
        if (!File.Exists(cfgPath))
        {
            try
            {
                new ClockConfig().ToJson();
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
}
