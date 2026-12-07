using System.IO;
using System.Windows.Media.Imaging;
using Abo.IconCacheTool.Models;

namespace Abo.IconCacheTool.Services;

/// <summary>
/// 把解析出的图标条目导出为 PNG 或 ICO 文件。
/// </summary>
public static class IconExportService
{
    /// <summary>
    /// 导出指定条目到目标目录，按选择格式落盘。
    /// </summary>
    /// <param name="entries">待导出条目。</param>
    /// <param name="targetDirectory">输出目录。</param>
    /// <param name="format">导出格式（PNG 或 ICO）。</param>
    /// <returns>成功导出的文件数。</returns>
    public static int Export(IReadOnlyList<CacheIconEntry> entries, string targetDirectory, ExportFormat format)
    {
        Directory.CreateDirectory(targetDirectory);
        var success = 0;
        var index = 0;

        foreach (var entry in entries)
        {
            index++;
            try
            {
                var baseName = Sanitize(entry.BuildFileName(index));
                var path = Path.Combine(targetDirectory,
                    format == ExportFormat.Ico
                        ? Path.ChangeExtension(baseName, "ico")
                        : Path.ChangeExtension(baseName, "png"));

                if (format == ExportFormat.Ico)
                {
                    WriteIco(entry.ImageData, path);
                }
                else
                {
                    WritePng(entry.ImageData, path);
                }

                success++;
            }
            catch
            {
                // 单条失败跳过，继续导出其余图标。
            }
        }

        return success;
    }

    /// <summary>
    /// 将原始图像数据解码后编码为 PNG 落盘。
    /// </summary>
    private static void WritePng(byte[] imageData, string path)
    {
        var decoder = BitmapFrame.Create(new MemoryStream(imageData), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(decoder);
        using var fs = File.Create(path);
        encoder.Save(fs);
    }

    /// <summary>
    /// 将原始图像数据打包为单图 ICO 落盘（32bpp BGRA）。
    /// </summary>
    private static void WriteIco(byte[] imageData, string path)
    {
        var decoder = BitmapFrame.Create(new MemoryStream(imageData), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        var rawWidth = decoder.PixelWidth == 0 ? 256 : decoder.PixelWidth;
        var rawHeight = decoder.PixelHeight == 0 ? 256 : decoder.PixelHeight;
        var width = (byte)Math.Min(256, rawWidth);
        var height = (byte)Math.Min(256, rawHeight);

        // 统一转成 32bpp BGRA 的 PNG 数据嵌入 ICO（Vista+ 支持 PNG 压缩条目）。
        var bgra = new FormatConvertedBitmap(decoder, System.Windows.Media.PixelFormats.Bgra32, null, 0);
        var pngEncoder = new PngBitmapEncoder();
        pngEncoder.Frames.Add(BitmapFrame.Create(bgra));
        using var pngStream = new MemoryStream();
        pngEncoder.Save(pngStream);
        var pngBytes = pngStream.ToArray();

        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        using var writer = new BinaryWriter(fs);

        // ICONDIR
        writer.Write((ushort)0);
        writer.Write((ushort)1);
        writer.Write((ushort)1);

        // ICONDIRENTRY（16 字节）
        writer.Write(rawWidth >= 256 ? (byte)0 : width);
        writer.Write(rawHeight >= 256 ? (byte)0 : height);
        writer.Write((byte)0);
        writer.Write((byte)0);
        writer.Write((ushort)1);
        writer.Write((ushort)32);
        writer.Write(pngBytes.Length);
        writer.Write(16 + 8);

        writer.Write(pngBytes);
    }

    /// <summary>
    /// 清理文件名中的非法字符。
    /// </summary>
    private static string Sanitize(string name)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(c, '_');
        }

        return name;
    }
}

/// <summary>
/// 导出格式选择。
/// </summary>
public enum ExportFormat
{
    /// <summary>PNG 图片。</summary>
    Png,

    /// <summary>ICO 图标。</summary>
    Ico,
}
