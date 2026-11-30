using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using QuickRecord.App.Localization;
using QuickRecord.Capture;

namespace QuickRecord.App;

public partial class SettingsWindow : Window
{
    private readonly LocalizationService _loc;
    private readonly IReadOnlyList<CapabilityResult> _capabilities;

    public SettingsWindow(LocalizationService loc, IReadOnlyList<CapabilityResult>? capabilities = null)
    {
        InitializeComponent();
        _loc = loc;
        _capabilities = capabilities ?? CapabilityDetector.DetectAll();
    }

    private void Nav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string tag) return;
        ContentPanel.Children.Clear();

        var title = new TextBlock { Text = tag switch
        {
            "Record" => "录制设置",
            "Audio" => "声音设置",
            "Mouse" => "鼠标与点击效果",
            "Hotkey" => "快捷键",
            "Save" => "保存设置",
            "Language" => _loc["Language"],
            "Capability" => "设备能力与兼容性",
            "Advanced" => "高级设置",
            _ => "设置"
        }, FontSize = 16, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 16) };
        ContentPanel.Children.Add(title);

        switch (tag)
        {
            case "Record": AddRecordSettings(); break;
            case "Audio": AddAudioSettings(); break;
            case "Language": AddLanguageSettings(); break;
            case "Capability": AddCapabilitySettings(); break;
            case "Save": AddSaveSettings(); break;
            default:
                ContentPanel.Children.Add(new TextBlock
                {
                    Text = "该分类设置将在对应里程碑实现（当前为 UI 骨架）。",
                    FontSize = 12, Foreground = System.Windows.Media.Brushes.SlateGray
                });
                break;
        }
    }

    private void AddRecordSettings()
    {
        ContentPanel.Children.Add(new TextBlock { Text = "高级参数放在此页，主界面只保留常用项。", FontSize = 12, Foreground = System.Windows.Media.Brushes.SlateGray, Margin = new Thickness(0, 0, 0, 12) });
        AddRow("分辨率 / FPS", MakeCombo(new[] { "720P / 30FPS", "1080P / 30FPS", "1080P / 60FPS" }, 1));
        AddRow("编码器", MakeCombo(new[] { "自动选择（推荐）", "Intel QSV", "NVIDIA NVENC", "AMD AMF", "x264 软件编码" }, 0));
        AddRow("码率", new TextBox { Text = "8000 kbps", Width = 160 });
    }

    private void AddAudioSettings()
    {
        AddRow("系统声音设备", MakeCombo(new[] { "默认输出设备" }, 0));
        AddRow("麦克风设备", MakeCombo(new[] { "默认输入设备" }, 0));
        ContentPanel.Children.Add(new CheckBox { Content = "系统声音与麦克风独立音轨", IsChecked = true, Margin = new Thickness(0, 6, 0, 0), FontSize = 13 });
    }

    private void AddLanguageSettings()
    {
        var note = new TextBlock { Text = _loc["RestartRequired"], FontSize = 12, Foreground = System.Windows.Media.Brushes.SlateGray, Margin = new Thickness(0, 0, 0, 12) };
        ContentPanel.Children.Add(note);
        var stack = new StackPanel { Orientation = Orientation.Horizontal };
        var zh = new RadioButton { Content = "简体中文（默认）", IsChecked = _loc.CurrentLanguage == "简体中文", Margin = new Thickness(0, 0, 20, 0), FontSize = 13 };
        var en = new RadioButton { Content = "English", IsChecked = _loc.CurrentLanguage == "English", FontSize = 13 };
        zh.Checked += (_, _) => _loc.SetLanguage("zh-CN");
        en.Checked += (_, _) => _loc.SetLanguage("en-US");
        stack.Children.Add(zh);
        stack.Children.Add(en);
        ContentPanel.Children.Add(stack);
    }

    private void AddCapabilitySettings()
    {
        ContentPanel.Children.Add(new TextBlock
        {
            Text = "本机检测结果：不支持的功能已在主界面灰掉。核心功能在普通 Windows 电脑上可用，高硬件要求的功能属于可选扩展。",
            FontSize = 12, Foreground = Brushes.SlateGray, TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 12)
        });

        foreach (var c in _capabilities)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };

            var (label, color) = c.State switch
            {
                CapabilityState.Supported => ("● 支持", Brushes.SeaGreen),
                CapabilityState.Limited => ("◐ 受限", Brushes.DarkGoldenrod),
                _ => ("○ 不支持", Brushes.IndianRed)
            };
            row.Children.Add(new TextBlock { Text = label, Width = 62, FontSize = 13, Foreground = color, VerticalAlignment = VerticalAlignment.Top });

            var info = new StackPanel { Width = 360 };
            var name = c.DisplayName + (c.IsExtension ? "（扩展）" : "");
            info.Children.Add(new TextBlock { Text = name, FontSize = 13, FontWeight = FontWeights.SemiBold });
            info.Children.Add(new TextBlock
            {
                Text = c.Detail, FontSize = 11, Foreground = Brushes.SlateGray,
                TextWrapping = TextWrapping.Wrap
            });
            row.Children.Add(info);
            ContentPanel.Children.Add(row);
        }
    }

    private void AddSaveSettings()
    {
        AddRow("保存路径", new TextBox { Text = "Recordings", Width = 220 });
        ContentPanel.Children.Add(new CheckBox { Content = "录制完成后自动打开文件夹", IsChecked = true, Margin = new Thickness(0, 6, 0, 0), FontSize = 13 });
    }

    private void AddRow(string label, Control control)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
        row.Children.Add(new TextBlock { Text = label, Width = 140, VerticalAlignment = VerticalAlignment.Center, FontSize = 13 });
        row.Children.Add(control);
        ContentPanel.Children.Add(row);
    }

    private static ComboBox MakeCombo(string[] items, int selectedIndex)
    {
        var cb = new ComboBox { Width = 180, SelectedIndex = selectedIndex };
        foreach (var i in items) cb.Items.Add(i);
        return cb;
    }
}
