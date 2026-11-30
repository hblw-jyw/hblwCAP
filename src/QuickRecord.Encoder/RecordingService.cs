using QuickRecord.Encoder;

namespace QuickRecord.Encoder;

/// <summary>
/// 录制文件管理服务：负责创建录制目录、生成文件名、列出历史记录。
/// 输出 MJPEG AVI（纯 C# 生成，零外部依赖），任何 Windows 可直接播放。
/// </summary>
public static class RecordingService
{
    private static string _rootDir = "";

    /// <summary>录制根目录（程序目录下 Recordings，可覆盖）</summary>
    public static string RootDirectory
    {
        get
        {
            if (!string.IsNullOrEmpty(_rootDir)) return _rootDir;
            var appDir = AppContext.BaseDirectory;
            _rootDir = Path.Combine(appDir, "Recordings");
            Directory.CreateDirectory(_rootDir);
            return _rootDir;
        }
        set
        {
            _rootDir = value;
            if (!string.IsNullOrEmpty(value)) Directory.CreateDirectory(value);
        }
    }

    /// <summary>生成录制文件名：yyyyMMdd_HHmmss_Mode.ext</summary>
    public static string GeneratePath(string mode, string extension = "avi")
    {
        var ext = extension.TrimStart('.');
        var name = $"{DateTime.Now:yyyyMMdd_HHmmss}_{mode}.{ext}";
        var path = Path.Combine(RootDirectory, name);
        var i = 1;
        while (File.Exists(path))
        {
            path = Path.Combine(RootDirectory, $"{DateTime.Now:yyyyMMdd_HHmmss}_{mode}_{i++}.{ext}");
        }
        return path;
    }

    /// <summary>列出历史录制文件（按时间倒序）</summary>
    public static IReadOnlyList<RecordingFile> ListRecordings()
    {
        if (!Directory.Exists(RootDirectory)) return Array.Empty<RecordingFile>();
        return Directory.GetFiles(RootDirectory)
            .Where(f => f.EndsWith(".avi", StringComparison.OrdinalIgnoreCase)
                     || f.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase))
            .Select(f => new FileInfo(f))
            .OrderByDescending(f => f.CreationTime)
            .Select(f => new RecordingFile
            {
                Path = f.FullName,
                FileName = f.Name,
                SizeBytes = f.Length,
                CreatedAt = f.CreationTime,
                Duration = EstimateDuration(f)
            })
            .ToList();
    }

    private static TimeSpan EstimateDuration(FileInfo file)
    {
        // MJPEG AVI：avih.dwMicroSecPerFrame 在偏移 32，dwTotalFrames 在偏移 48
        try
        {
            using var fs = File.OpenRead(file.FullName);
            if (fs.Length < 56) return TimeSpan.Zero;
            var buf = new byte[56];
            fs.ReadExactly(buf);
            var usPerFrame = BitConverter.ToInt32(buf, 32);
            var totalFrames = BitConverter.ToInt32(buf, 48);
            if (usPerFrame <= 0 || totalFrames <= 0) return TimeSpan.Zero;
            return TimeSpan.FromMilliseconds(totalFrames * usPerFrame / 1000.0);
        }
        catch { return TimeSpan.Zero; }
    }

    public static void OpenFolder()
    {
        if (Directory.Exists(RootDirectory))
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", RootDirectory));
    }
}

public sealed class RecordingFile
{
    public required string Path { get; init; }
    public required string FileName { get; init; }
    public long SizeBytes { get; init; }
    public DateTime CreatedAt { get; init; }
    public TimeSpan Duration { get; init; }

    public string SizeText => SizeBytes >= 1024 * 1024
        ? $"{SizeBytes / 1024.0 / 1024.0:F1} MB"
        : $"{SizeBytes / 1024.0:F0} KB";
    public string DurationText => Duration == TimeSpan.Zero ? "--" : $"{Duration:mm\\:ss}";
}
