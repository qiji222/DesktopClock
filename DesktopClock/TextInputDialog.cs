using System;
using System.Windows;
using System.Windows.Controls;

namespace DesktopClock;

/// <summary>文本输入对话框（用于编辑音频源关键字等）。</summary>
public static class TextInputDialog
{
    /// <summary>弹出文本输入框，返回输入内容（null 表示取消）。</summary>
    public static string? Show(string title, string label, string current, Window? owner = null)
    {
        var win = new Window
        {
            Title = title,
            Width = 420,
            Height = 170,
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
            Text = current ?? "",
            Margin = new Thickness(0, 0, 0, 10),
        };

        string? result = null;

        var okBtn = new Button { Content = "确定", Width = 80, Margin = new Thickness(6, 0, 0, 0), IsDefault = true };
        var cancelBtn = new Button { Content = "取消", Width = 80, IsCancel = true };
        okBtn.Click += (_, _) =>
        {
            result = text.Text;
            win.DialogResult = true;
            win.Close();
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
