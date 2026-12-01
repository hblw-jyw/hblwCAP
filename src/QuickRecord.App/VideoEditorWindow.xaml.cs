using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using QuickRecord.Encoder;
using QuickRecord.Video;

namespace QuickRecord.App;

public partial class VideoEditorWindow : Window
{
    private VideoInfo? _info;

    public VideoEditorWindow()
    {
        InitializeComponent();
    }

    /// <summary>直接载入指定视频（用于录制完成后的"剪辑"闭环）</summary>
    public VideoEditorWindow(string filePath) : this()
    {
        Loaded += (_, _) => LoadFile(filePath);
    }

    private void LoadFile(string path)
    {
        _info = VideoEditorService.GetInfo(path);
        if (_info is null) { StatusText.Text = "无法读取该视频"; return; }
        FileLabel.Text = _info.FileName;
        DurationText.Text = _info.DurationText;
        ResolutionText.Text = _info.ResolutionText;
        CodecText.Text = _info.Codec.Length > 22 ? _info.Codec[..22] + "…" : _info.Codec;
        AudioText.Text = string.IsNullOrEmpty(_info.AudioCodec) ? "无" : (_info.AudioCodec.Length > 12 ? _info.AudioCodec[..12] + "…" : _info.AudioCodec);
        EndBox.Text = FormatTime(_info.Duration);
        StatusText.Text = $"已载入 · {_info.SizeBytes / 1024 / 1024.0:F1} MB";
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "选择要剪辑的视频",
            Filter = "视频文件 (*.mp4;*.avi;*.mkv;*.mov)|*.mp4;*.avi;*.mkv;*.mov|所有文件 (*.*)|*.*",
            CheckFileExists = true
        };
        if (dlg.ShowDialog() != true) return;

        LoadFile(dlg.FileName);
    }

    private void Trim_Click(object sender, RoutedEventArgs e)
    {
        if (_info is null) { StatusText.Text = "请先打开视频"; return; }
        if (!TryParseTime(StartBox.Text, out var start) || !TryParseTime(EndBox.Text, out var end))
        {
            StatusText.Text = "时间格式错误，请用 分:秒.毫秒（如 00:05.500）";
            return;
        }
        if (end <= start) { StatusText.Text = "结束时间必须大于开始时间"; return; }
        if (end > _info.Duration) { StatusText.Text = $"结束时间超过视频时长（{_info.DurationText}）"; return; }

        StatusText.Text = "正在剪切…";
        var ext = Path.GetExtension(_info.Path);
        var name = $"{Path.GetFileNameWithoutExtension(_info.FileName)}_trim_{DateTime.Now:HHmmss}{ext}";
        var output = Path.Combine(RecordingService.RootDirectory, name);
        if (File.Exists(output)) output = Path.Combine(RecordingService.RootDirectory, $"{Path.GetFileNameWithoutExtension(name)}_{DateTime.Now:fff}{ext}");

        var result = VideoEditorService.Trim(_info, start, end, output, PreciseCheck.IsChecked == true);
        StatusText.Text = result.Success
            ? $"已保存 · {Path.GetFileName(result.OutputPath)} · {result.Mode}"
            : $"剪切失败：{result.Error}";
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e) => RecordingService.OpenFolder();

    private static bool TryParseTime(string text, out TimeSpan value)
    {
        value = TimeSpan.Zero;
        if (string.IsNullOrWhiteSpace(text)) return false;
        text = text.Trim();
        // 支持 mm:ss.mmm
        if (text.Contains(':'))
        {
            var parts = text.Split(':');
            if (parts.Length != 2) return false;
            if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var m)) return false;
            if (!double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var s)) return false;
            value = TimeSpan.FromMinutes(m).Add(TimeSpan.FromSeconds(s));
            return true;
        }
        // 支持纯秒数
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var sec))
        {
            value = TimeSpan.FromSeconds(sec);
            return true;
        }
        return false;
    }

    private static string FormatTime(TimeSpan t) => $"{t.Minutes:D2}:{t.Seconds:D2}.{t.Milliseconds:D3}";
}
