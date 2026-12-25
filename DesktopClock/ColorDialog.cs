using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace DesktopClock;

/// <summary>颜色选择对话框：通过 RGB 数值选择颜色，带实时预览。</summary>
public static class ColorDialog
{
    /// <summary>打开颜色选择框，返回选中的 RGB（null 表示取消）。</summary>
    public static int[]? Show(int[] current, Window? owner = null)
    {
        var win = new Window
        {
            Title = "选择颜色",
            Width = 360,
            Height = 330,
            WindowStartupLocation = owner != null
                ? WindowStartupLocation.CenterOwner
                : WindowStartupLocation.CenterScreen,
            ResizeMode = ResizeMode.NoResize,
            Owner = owner,
            ShowInTaskbar = false,
            Topmost = true,
        };

        var rBox = new TextBox { Text = current.Length == 3 ? current[0].ToString() : "0", Width = 60 };
        var gBox = new TextBox { Text = current.Length == 3 ? current[1].ToString() : "0", Width = 60 };
        var bBox = new TextBox { Text = current.Length == 3 ? current[2].ToString() : "0", Width = 60 };
        var preview = new Border
        {
            Height = 48,
            Margin = new Thickness(0, 8, 0, 8),
            BorderBrush = Brushes.Gray,
            BorderThickness = new Thickness(1),
            Background = new SolidColorBrush(ColorFromRgb(current)),
        };
        var hexText = new TextBlock { Text = "#000000", VerticalAlignment = VerticalAlignment.Center };

        int[]? result = null;

        void Refresh()
        {
            var rgb = ParseRgb(rBox.Text, gBox.Text, bBox.Text);
            preview.Background = new SolidColorBrush(ColorFromRgb(rgb));
            hexText.Text = $"#{rgb[0]:X2}{rgb[1]:X2}{rgb[2]:X2}";
        }

        rBox.TextChanged += (_, _) => Refresh();
        gBox.TextChanged += (_, _) => Refresh();
        bBox.TextChanged += (_, _) => Refresh();

        var okBtn = new Button { Content = "确定", Width = 80, Margin = new Thickness(6, 0, 0, 0), IsDefault = true };
        var cancelBtn = new Button { Content = "取消", Width = 80, IsCancel = true };
        okBtn.Click += (_, _) =>
        {
            result = ParseRgb(rBox.Text, gBox.Text, bBox.Text);
            win.DialogResult = true;
            win.Close();
        };

        var grid = new Grid { Margin = new Thickness(14) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        grid.Children.Add(MakeRow("红 (R)：", rBox, grid, 0));
        grid.Children.Add(MakeRow("绿 (G)：", gBox, grid, 1));
        grid.Children.Add(MakeRow("蓝 (B)：", bBox, grid, 2));

        preview.SetValue(Grid.RowProperty, 3);
        grid.Children.Add(preview);
        hexText.SetValue(Grid.RowProperty, 4);
        hexText.Margin = new Thickness(0, 0, 0, 10);
        grid.Children.Add(hexText);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        buttons.Children.Add(cancelBtn);
        buttons.Children.Add(okBtn);
        buttons.SetValue(Grid.RowProperty, 5);
        grid.Children.Add(buttons);

        win.Content = grid;
        win.Loaded += (_, _) => rBox.Focus();
        Refresh();
        win.ShowDialog();
        return result;
    }

    private static UIElement MakeRow(string label, TextBox box, Grid grid, int row)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
        panel.Children.Add(new TextBlock
        {
            Text = label,
            Width = 70,
            VerticalAlignment = VerticalAlignment.Center,
        });
        panel.Children.Add(box);
        panel.SetValue(Grid.RowProperty, row);
        return panel;
    }

    private static int[] ParseRgb(string r, string g, string b)
    {
        return new[]
        {
            ClampInt(r), ClampInt(g), ClampInt(b),
        };
    }

    private static int ClampInt(string text)
    {
        if (int.TryParse(text.Trim(), out var v))
            return Math.Clamp(v, 0, 255);
        return 0;
    }

    private static Color ColorFromRgb(int[] rgb)
    {
        if (rgb is { Length: 3 })
        {
            return Color.FromRgb(
                (byte)Math.Clamp(rgb[0], 0, 255),
                (byte)Math.Clamp(rgb[1], 0, 255),
                (byte)Math.Clamp(rgb[2], 0, 255));
        }
        return Colors.White;
    }
}
