using System.Diagnostics;
using System.Text;

namespace QuickRecord.Encoder;

/// <summary>
/// 通过随包内置的 FFmpeg 将 BGRA32 帧编码为 H.264 MP4。
/// 相比自写 MJPEG AVI：文件小得多、画质好、通用性强，是推荐的默认编码方式。
/// FFmpeg 路径来自随包目录（third_party/ffmpeg/bin/ffmpeg.exe），
/// 随程序分发，不依赖用户电脑环境——这满足"换电脑即可用"的便携要求，
/// 同时不必牺牲编码效果（用户 clarified：不追求免安装，重点是功能与效果）。
/// </summary>
public sealed class FfmpegMp4Writer : IDisposable
{
    private readonly Process _process;
    private readonly Stream _stdin;
    private readonly int _width;
    private readonly int _height;
    private readonly int _fps;
    private bool _disposed;

    public string FilePath { get; }

    public FfmpegMp4Writer(string ffmpegPath, string outputPath, int width, int height, int fps)
    {
        if (!File.Exists(ffmpegPath)) throw new FileNotFoundException("找不到随包 FFmpeg", ffmpegPath);
        _width = width;
        _height = height;
        _fps = fps;
        FilePath = outputPath;

        var dir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        // rawvideo BGRA -> libx264 -> MP4；yuv420p 保证最大兼容性
        var args = new StringBuilder();
        args.Append("-hide_banner -loglevel error -y ");
        args.Append($"-f rawvideo -pix_fmt bgra -s {width}x{height} -r {fps} -i pipe:0 ");
        args.Append("-c:v libx264 -preset veryfast -crf 23 -pix_fmt yuv420p -movflags +faststart ");
        args.Append($"\"{outputPath}\"");

        var psi = new ProcessStartInfo(ffmpegPath)
        {
            Arguments = args.ToString(),
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardInputEncoding = Encoding.ASCII
        };
        _process = new Process { StartInfo = psi };
        if (!_process.Start()) throw new InvalidOperationException("FFmpeg 进程启动失败");
        _stdin = _process.StandardInput.BaseStream;

        // 异步读取 stderr 避免管道填满导致阻塞
        _ = _process.StandardError.ReadToEndAsync();
    }

    private readonly object _writeLock = new();

    public void WriteFrame(byte[] bgra)
    {
        lock (_writeLock)
        {
            if (_disposed) return; // 停止后丢弃迟到帧，不抛异常打断采集线程
            var expected = _width * _height * 4;
            if (bgra.Length < expected) throw new ArgumentException("帧数据长度不足", nameof(bgra));
            _stdin.Write(bgra, 0, expected);
        }
    }

    public void Dispose()
    {
        lock (_writeLock)
        {
            if (_disposed) return;
            _disposed = true;
            try
            {
                // 关闭 stdin 通知 ffmpeg 输入结束，它会写入 MP4 尾部 moov 索引后正常退出。
                // 必须等待其正常退出；超时 Kill 会产生损坏文件。
                _stdin.Flush();
                _stdin.Close();
                // 等待 ffmpeg 写完 moov 索引并正常退出（这是文件可播放的关键）
                _process.WaitForExit(30_000);
            }
            catch { /* 忽略关闭异常 */ }
            finally
            {
                // 仅在进程已退出时释放对象；未退出则让其自然完成，避免中途杀掉产生坏文件
                if (_process.HasExited) _process.Dispose();
            }
        }
    }

    public static string? FindBundledFFmpeg()
    {
        var appDir = AppContext.BaseDirectory;
        var candidates = new[]
        {
            Path.Combine(appDir, "third_party", "ffmpeg", "bin", "ffmpeg.exe"),
            Path.Combine(appDir, "FFmpeg", "ffmpeg.exe"),
            Path.Combine(appDir, "ffmpeg.exe")
        };
        return candidates.FirstOrDefault(File.Exists);
    }
}
