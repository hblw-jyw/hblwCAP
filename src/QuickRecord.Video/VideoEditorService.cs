using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace QuickRecord.Video;

/// <summary>
/// 视频剪辑服务：基于随包 FFmpeg，实现打开信息、剪切导出。
/// 核心原则（PRD 第 10 节）：
/// - 剪切后另存为新文件，永不覆盖源文件
/// - 快速流复制优先；精确剪切需重编码
/// - 剪切失败保留原始文件和日志
/// </summary>
public static class VideoEditorService
{
    private static string? FindFFmpeg()
    {
        var appDir = AppContext.BaseDirectory;
        var candidates = new[]
        {
            Path.Combine(appDir, "third_party", "ffmpeg", "bin", "ffmpeg.exe"),
            Path.Combine(appDir, "ffmpeg.exe")
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    /// <summary>读取视频信息（时长、分辨率、编码）</summary>
    public static VideoInfo? GetInfo(string path)
    {
        var ffmpeg = FindFFmpeg();
        if (ffmpeg is null || !File.Exists(path)) return null;

        try
        {
            var psi = new ProcessStartInfo(ffmpeg)
            {
                Arguments = $"-hide_banner -i \"{path}\"",
                UseShellExecute = false,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            using var proc = Process.Start(psi);
            if (proc is null) return null;
            var output = proc.StandardError.ReadToEnd();
            proc.WaitForExit(5000);

            var info = new VideoInfo { Path = path, FileName = Path.GetFileName(path), SizeBytes = new FileInfo(path).Length };

            var durMatch = Regex.Match(output, @"Duration:\s*(\d+):(\d+):(\d+\.?\d*)");
            if (durMatch.Success)
            {
                var h = int.Parse(durMatch.Groups[1].Value);
                var m = int.Parse(durMatch.Groups[2].Value);
                var s = double.Parse(durMatch.Groups[3].Value, CultureInfo.InvariantCulture);
                info.Duration = TimeSpan.FromHours(h).Add(TimeSpan.FromMinutes(m)).Add(TimeSpan.FromSeconds(s));
            }

            var videoMatch = Regex.Match(output, @"Video:\s*([^,]+).*?(\d{2,5})x(\d{2,5})");
            if (videoMatch.Success)
            {
                info.Codec = videoMatch.Groups[1].Value.Trim();
                info.Width = int.Parse(videoMatch.Groups[2].Value);
                info.Height = int.Parse(videoMatch.Groups[3].Value);
            }

            var audioMatch = Regex.Match(output, @"Audio:\s*([^,\n]+)");
            if (audioMatch.Success) info.AudioCodec = audioMatch.Groups[1].Value.Trim();

            return info.Duration > TimeSpan.Zero || info.Width > 0 ? info : null;
        }
        catch { return null; }
    }

    /// <summary>
    /// 剪切视频。precise=false 用流复制（快，关键帧对齐）；true 用重编码（精确到帧）。
    /// 输出路径由调用方生成，保证不覆盖源文件。
    /// </summary>
    public static TrimResult Trim(VideoInfo info, TimeSpan start, TimeSpan end, string outputPath, bool precise)
    {
        var ffmpeg = FindFFmpeg();
        if (ffmpeg is null) return new TrimResult { Success = false, Error = "找不到随包 FFmpeg" };
        if (end <= start) return new TrimResult { Success = false, Error = "结束时间必须大于开始时间" };
        if (string.Equals(Path.GetFullPath(info.Path), Path.GetFullPath(outputPath), StringComparison.OrdinalIgnoreCase))
            return new TrimResult { Success = false, Error = "不允许覆盖源文件" };

        try
        {
            var dir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            var startStr = FormatTime(start);
            var durationStr = FormatTime(end - start);
            var args = precise
                ? $"-hide_banner -loglevel error -y -ss {startStr} -i \"{info.Path}\" -t {durationStr} -c:v libx264 -preset veryfast -crf 23 -c:a aac -movflags +faststart \"{outputPath}\""
                : $"-hide_banner -loglevel error -y -ss {startStr} -i \"{info.Path}\" -t {durationStr} -c copy -movflags +faststart \"{outputPath}\"";

            var psi = new ProcessStartInfo(ffmpeg)
            {
                Arguments = args,
                UseShellExecute = false,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            using var proc = Process.Start(psi);
            if (proc is null) return new TrimResult { Success = false, Error = "FFmpeg 启动失败" };
            var err = proc.StandardError.ReadToEnd();
            proc.WaitForExit(300_000);

            if (proc.ExitCode != 0 || !File.Exists(outputPath) || new FileInfo(outputPath).Length == 0)
                return new TrimResult { Success = false, Error = string.IsNullOrWhiteSpace(err) ? "剪切失败" : err.Trim() };

            return new TrimResult
            {
                Success = true,
                OutputPath = outputPath,
                SizeBytes = new FileInfo(outputPath).Length,
                Mode = precise ? "精确剪切（重编码）" : "快速剪切（流复制）"
            };
        }
        catch (Exception ex)
        {
            return new TrimResult { Success = false, Error = ex.Message };
        }
    }

    private static string FormatTime(TimeSpan t) =>
        t.TotalHours >= 1
            ? $"{(int)t.TotalHours}:{t.Minutes:D2}:{t.Seconds:D2}.{t.Milliseconds:D3}"
            : $"{t.Minutes}:{t.Seconds:D2}.{t.Milliseconds:D3}";
}

public sealed class VideoInfo
{
    public required string Path { get; init; }
    public required string FileName { get; init; }
    public TimeSpan Duration { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public string Codec { get; set; } = "";
    public string AudioCodec { get; set; } = "";
    public long SizeBytes { get; init; }
    public string DurationText => $"{Duration:mm\\:ss}";
    public string ResolutionText => Width > 0 ? $"{Width}x{Height}" : "--";
}

public sealed class TrimResult
{
    public bool Success { get; init; }
    public string OutputPath { get; init; } = "";
    public long SizeBytes { get; init; }
    public string Mode { get; init; } = "";
    public string Error { get; init; } = "";
}
