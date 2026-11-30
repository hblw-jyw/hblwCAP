using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;

namespace QuickRecord.Encoder;

/// <summary>
/// 纯 C# 的 MJPEG AVI 封装器，零外部依赖（仅用 .NET 内置 System.Drawing）。
/// 为什么不用 FFmpeg：绿色便携要求换电脑零依赖，FFmpeg 是外部二进制，
/// 版本/构建配置/许可证都会引入环境差异。MJPEG AVI 用 Windows 内置 JPEG 编码，
/// 任何 Windows 都能播放，文件可直接双击打开。
/// 缺点：无音频、体积比 H.264 大；音频与 H.264 作为后续扩展（见能力矩阵）。
/// </summary>
public sealed class MjpegAviWriter : IDisposable
{
    private readonly string _path;
    private readonly int _width;
    private readonly int _height;
    private readonly int _fps;
    private readonly List<(int offset, int size)> _frames = new();
    private readonly FileStream _stream;
    private readonly BinaryWriter _writer;
    private readonly ImageCodecInfo _jpegCodec;
    private readonly EncoderParameters _jpegParams;

    // 写入时记录各需回填字段的文件偏移
    private int _riffSizePos;
    private int _hdrlSizePos;
    private int _avihTotalFramesPos;
    private int _strhLengthPos;
    private int _moviSizePos;
    private bool _disposed;

    public string FilePath => _path;
    public int FrameCount => _frames.Count;

    public MjpegAviWriter(string path, int width, int height, int fps)
    {
        _path = path;
        _width = width;
        _height = height;
        _fps = fps;
        _jpegCodec = GetJpegCodec();
        _jpegParams = new EncoderParameters(1);
        _jpegParams.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 85L);

        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        _stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
        _writer = new BinaryWriter(_stream);
        WriteHeaders();
    }

    /// <summary>写入一帧 BGRA32 数据</summary>
    public void WriteFrame(byte[] bgra, int width, int height)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(MjpegAviWriter));
        if (bgra.Length < width * height * 4) throw new ArgumentException("帧数据长度不足", nameof(bgra));

        using var frame = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        var data = frame.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try { Marshal.Copy(bgra, 0, data.Scan0, width * height * 4); }
        finally { frame.UnlockBits(data); }

        using var ms = new MemoryStream();
        frame.Save(ms, _jpegCodec, _jpegParams);
        var jpeg = ms.ToArray();

        var chunkOffset = (int)_stream.Position;
        _writer.Write(FourCc("00dc"));
        _writer.Write(jpeg.Length);
        _writer.Write(jpeg);
        if ((jpeg.Length & 1) != 0) _writer.Write((byte)0); // AVI chunk 2 字节对齐
        _frames.Add((chunkOffset, jpeg.Length));
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { FinalizeHeaders(); }
        finally
        {
            _writer.Flush();
            _writer.Dispose();
            _stream.Dispose();
            _jpegParams.Dispose();
        }
    }

    private void WriteHeaders()
    {
        // ---- RIFF 'AVI ' ----
        _writer.Write(FourCc("RIFF"));
        _riffSizePos = (int)_stream.Position;
        _writer.Write(0); // 回填
        _writer.Write(FourCc("AVI "));

        // ---- LIST hdrl ----
        _writer.Write(FourCc("LIST"));
        _hdrlSizePos = (int)_stream.Position;
        _writer.Write(0); // 回填
        var hdrlDataStart = (int)_stream.Position;
        _writer.Write(FourCc("hdrl"));
        var hdrlListStart = hdrlDataStart - 4; // LIST chunk 起点

        // ---- avih MainAVIHeader, 56 bytes ----
        _writer.Write(FourCc("avih"));
        _writer.Write(56);
        _writer.Write(1_000_000 / _fps);  // dwMicroSecPerFrame
        _writer.Write(0);                 // dwMaxBytesPerSec
        _writer.Write(0);                 // dwPaddingGranularity
        _writer.Write(0x10);              // dwFlags = AVIF_HASINDEX
        _avihTotalFramesPos = (int)_stream.Position;
        _writer.Write(0);                 // dwTotalFrames 回填
        _writer.Write(0);                 // dwInitialFrames
        _writer.Write(1);                 // dwStreams
        _writer.Write(0);                 // dwSuggestedBufferSize
        _writer.Write(_width);
        _writer.Write(_height);
        _writer.Write(0); _writer.Write(0); _writer.Write(0); _writer.Write(0); // reserved[4]

        // ---- LIST strl ----
        _writer.Write(FourCc("LIST"));
        var strlSizePos = (int)_stream.Position;
        _writer.Write(0); // 回填
        var strlListStart = strlSizePos - 4;
        _writer.Write(FourCc("strl"));

        // ---- strh AVISTREAMHEADER, 56 bytes ----
        _writer.Write(FourCc("strh"));
        _writer.Write(56);
        _writer.Write(FourCc("vids"));
        _writer.Write(FourCc("MJPG"));
        _writer.Write(0u);       // dwFlags
        _writer.Write((ushort)0);// wPriority
        _writer.Write((ushort)0);// wLanguage
        _writer.Write(0);        // dwInitialFrames
        _writer.Write(1);        // dwScale
        _writer.Write(_fps);     // dwRate
        _writer.Write(0);        // dwStart
        _strhLengthPos = (int)_stream.Position;
        _writer.Write(0);        // dwLength 回填
        _writer.Write(0);        // dwSuggestedBufferSize
        _writer.Write(0);        // dwQuality
        _writer.Write(0);        // dwSampleSize
        _writer.Write((short)0); _writer.Write((short)0); _writer.Write((short)0); _writer.Write((short)0); // rcFrame

        // ---- strf BITMAPINFOHEADER, 40 bytes ----
        _writer.Write(FourCc("strf"));
        _writer.Write(40);
        _writer.Write(40u);      // biSize
        _writer.Write(_width);
        _writer.Write(_height);
        _writer.Write((ushort)1); // biPlanes
        _writer.Write((ushort)24);// biBitCount
        _writer.Write(FourCc("MJPG")); // biCompression
        _writer.Write(_width * _height * 3); // biSizeImage
        _writer.Write(0); _writer.Write(0); _writer.Write(0u); _writer.Write(0u);

        // strl size = 从 strl 数据起点("strl"四字符)到 movi LIST 开始
        _strlSizePos = strlSizePos;
        _strlListStart = strlListStart;
        _hdrlListStart = hdrlListStart;

        // ---- LIST movi ----
        _writer.Write(FourCc("LIST"));
        _moviSizePos = (int)_stream.Position;
        _writer.Write(0); // 回填
        _writer.Write(FourCc("movi"));
        _moviDataStart = (int)_stream.Position; // 帧 chunk 从这里开始
    }

    private int _strlSizePos, _strlListStart, _hdrlListStart, _moviDataStart;

    private void FinalizeHeaders()
    {
        var idxOffset = (int)_stream.Position; // idx1 起始

        // ---- idx1 索引 ----
        _writer.Write(FourCc("idx1"));
        _writer.Write(_frames.Count * 16);
        foreach (var (offset, size) in _frames)
        {
            _writer.Write(FourCc("00dc"));
            _writer.Write(0x10u);              // AVIIF_KEYFRAME
            _writer.Write(offset - _moviDataStart + 4); // chunk 数据相对 movi 列表起点
            _writer.Write(size);
        }
        var eof = (int)_stream.Position;

        // 回填 movi size：从 "movi" 四字符之后到 idx1 之前
        WriteAt(_moviSizePos, idxOffset - (_moviSizePos + 8));

        // 回填 strl size：从 "strl" 之后到 movi LIST 起点
        var strlDataStart = _strlListStart + 8;
        WriteAt(_strlSizePos, _moviListStart - strlDataStart);

        // 回填 hdrl size：从 "hdrl" 之后到 movi LIST 起点
        var hdrlDataStart = _hdrlListStart + 8;
        WriteAt(_hdrlSizePos, _moviListStart - hdrlDataStart);

        // 回填帧数
        WriteAt(_avihTotalFramesPos, _frames.Count);
        WriteAt(_strhLengthPos, _frames.Count);

        // 回填 RIFF 大小 = 文件总长 - 8
        WriteAt(_riffSizePos, eof - 8);

        _stream.Position = eof;
    }

    private int _moviListStart => _moviSizePos - 4;

    private void WriteAt(int offset, int value)
    {
        var pos = _stream.Position;
        _stream.Position = offset;
        _writer.Write(value);
        _stream.Position = pos;
    }

    private static byte[] FourCc(string s)
    {
        if (s.Length != 4) throw new ArgumentException("FOURCC 必须是 4 个字符", nameof(s));
        return Encoding.ASCII.GetBytes(s);
    }

    private static ImageCodecInfo GetJpegCodec()
    {
        foreach (var c in ImageCodecInfo.GetImageEncoders())
            if (c.MimeType == "image/jpeg") return c;
        throw new PlatformNotSupportedException("系统未提供 JPEG 编码器");
    }
}
