using System;
using System.Windows;
using System.Windows.Controls;

namespace DesktopClock;

/// <summary>数字输入对话框：用于手动输入字号等数值。</summary>
public static class NumberInputDialog
{
    /// <summary>弹出数字输入框，返回输入值（null 表示取消）。</summary>
    public static double? Show(string title, string label, double current, double min, double max, Window? owner = null)
    {
        var win = new Window
        {
            Title = title,
            Width = 260,
            Height = 160,
            WindowStartupLocation = owner != null
                ? WindowStartupLocation.CenterOwner
                : WindowStartupLocation.CenterScreen,
            ResizeMode = ResizeMode.NoResize,
            Owner = owner,
            ShowInTaskbar = false,
            Topmost = true,
        };

        var text = new TextBox
        {
            Text = current.ToString("0.##"),
            Width = 120,
            Margin = new Thickness(0, 0, 0, 10),
        };

        double? result = null;

        var okBtn = new Button { Content = "确定", Width = 80, Margin = new Thickness(6, 0, 0, 0), IsDefault = true };
        var cancelBtn = new Button { Content = "取消", Width = 80, IsCancel = true };
        okBtn.Click += (_, _) =>
        {
            if (double.TryParse(text.Text.Trim(), out var v))
            {
                result = Math.Clamp(v, min, max);
                win.DialogResult = true;
                win.Close();
            }
        };

        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 0, 0, 8) });
        panel.Children.Add(text);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(cancelBtn);
        buttons.Children.Add(okBtn);
        panel.Children.Add(buttons);

        win.Content = panel;
        win.Loaded += (_, _) =>
        {
            text.Focus();
            text.SelectAll();
        };
        win.ShowDialog();
        return result;
    }
}
