using System.IO;
using System.Text;
using Abo.IconCacheTool.Models;

namespace Abo.IconCacheTool.Services;

/// <summary>
/// 解析 Windows 图标缓存 iconcache_*.db。
/// 文件头与条目均以 "CMMM" 签名开始；条目内图片为标准 BMP 或 PNG/JPEG 字节流。
/// </summary>
public static class IconCacheParser
{
    private static readonly byte[] Signature = { 0x43, 0x4D, 0x4D, 0x4D };

    /// <summary>
    /// 解析单个缓存文件，返回其中可识别的图标条目。
    /// </summary>
    /// <param name="filePath">iconcache_*.db 完整路径。</param>
    /// <returns>解析出的图标条目列表。</returns>
    public static List<CacheIconEntry> ParseFile(string filePath)
    {
        var result = new List<CacheIconEntry>();
        var bytes = ReadBytesShared(filePath);
        if (bytes.Length < 0x18 || !HasSignature(bytes, 0))
        {
            return result;
        }

        var fileName = Path.GetFileName(filePath);
        var category = ExtractCategory(fileName);
        var index = 0;

        // 条目从文件头之后开始，按条目大小顺序跳转；条目大小非法时退化为签名扫描。
        var cursor = 0x18;
        while (cursor + 0x40 <= bytes.Length)
        {
            if (!HasSignature(bytes, cursor))
            {
                cursor++;
                continue;
            }

            var entrySize = BitConverter.ToUInt32(bytes, cursor + 4);
            if (entrySize < 0x40 || cursor + entrySize > bytes.Length)
            {
                cursor++;
                continue;
            }

            var dataSize = BitConverter.ToInt32(bytes, cursor + 0x18);
            var width = BitConverter.ToInt32(bytes, cursor + 0x1C);
            var height = BitConverter.ToInt32(bytes, cursor + 0x20);
            var hashText = ReadHashText(bytes, cursor);

            var image = ExtractImage(bytes, cursor, entrySize, dataSize);
            if (image.Length == 0)
            {
                cursor += (int)entrySize;
                continue;
            }

            result.Add(new CacheIconEntry
            {
                SourceFile = fileName,
                Category = category,
                Offset = cursor,
                HashText = hashText,
                Width = width,
                Height = height,
                DataSize = dataSize,
                ImageData = image,
                Format = DetectFormat(image)
            });

            index++;
            cursor += (int)entrySize;
        }

        return result;
    }

    /// <summary>
    /// 从指定目录读取全部 iconcache_*.db 并汇总条目。
    /// </summary>
    /// <param name="directory">缓存目录。</param>
    /// <returns>所有文件解析出的条目。</returns>
    public static List<CacheIconEntry> ParseDirectory(string directory)
    {
        var all = new List<CacheIconEntry>();
        var files = Directory.GetFiles(directory, "iconcache_*.db")
            .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase);

        foreach (var file in files)
        {
            try
            {
                all.AddRange(ParseFile(file));
            }
            catch
            {
                // 单个文件被占用或损坏时跳过，不影响其余缓存。
            }
        }

        return DedupeByHash(all);
    }

    /// <summary>
    /// 同一哈希跨尺寸合并，保留像素面积最大的一张；无哈希条目各自保留。
    /// </summary>
    public static List<CacheIconEntry> DedupeByHash(IReadOnlyList<CacheIconEntry> entries)
    {
        var best = new Dictionary<string, CacheIconEntry>();
        var uniqueNoHash = new List<CacheIconEntry>();

        foreach (var entry in entries)
        {
            if (string.IsNullOrWhiteSpace(entry.HashText))
            {
                uniqueNoHash.Add(entry);
                continue;
            }

            var area = entry.Width * entry.Height;
            if (!best.TryGetValue(entry.HashText, out var current) || area > current.Width * current.Height)
            {
                best[entry.HashText] = entry;
            }
        }

        return best.Values.Concat(uniqueNoHash).ToList();
    }

    /// <summary>
    /// 以共享读方式读取被 explorer 独占占用的 db 文件；失败返回空数组。
    /// </summary>
    private static byte[] ReadBytesShared(string filePath)
    {
        try
        {
            using var stream = new FileStream(
                filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            return memory.ToArray();
        }
        catch
        {
            return Array.Empty<byte>();
        }
    }

    /// <summary>
    /// 判定指定偏移处是否为 CMMM 签名。
    /// </summary>
    private static bool HasSignature(byte[] bytes, int offset)
    {
        if (offset + 4 > bytes.Length)
        {
            return false;
        }

        return bytes[offset] == Signature[0]
            && bytes[offset + 1] == Signature[1]
            && bytes[offset + 2] == Signature[2]
            && bytes[offset + 3] == Signature[3];
    }

    /// <summary>
    /// 按条目尾部回退 dataSize 提取图像字节；签名不合法时回退为前导扫描。
    /// </summary>
    private static byte[] ExtractImage(byte[] bytes, int entryStart, uint entrySize, int dataSize)
    {
        if (dataSize <= 0 || dataSize > entrySize)
        {
            return Array.Empty<byte>();
        }

        var imageOffset = entryStart + (int)entrySize - dataSize;
        if (imageOffset < entryStart || imageOffset + dataSize > bytes.Length)
        {
            return Array.Empty<byte>();
        }

        // 直接取尾部 dataSize 字节，校验图像签名。
        var direct = new byte[dataSize];
        Array.Copy(bytes, imageOffset, direct, 0, dataSize);
        if (LooksLikeImage(direct))
        {
            return direct;
        }

        // 部分条目数据前存在前导字节，扫描条目范围内首个图像签名位置。
        var scanLimit = imageOffset;
        for (var i = entryStart + 0x38; i < scanLimit; i++)
        {
            if (HasImageSignature(bytes, i, out var length))
            {
                var len = Math.Min(length, bytes.Length - i);
                var slice = new byte[len];
                Array.Copy(bytes, i, slice, 0, len);
                return slice;
            }
        }

        return Array.Empty<byte>();
    }

    /// <summary>
    /// 判断字节数组头部是否为已知图像格式签名。
    /// </summary>
    private static bool LooksLikeImage(byte[] data)
    {
        return HasImageSignature(data, 0, out _);
    }

    /// <summary>
    /// 在指定偏移检测 PNG/BMP/JPEG 签名。
    /// </summary>
    private static bool HasImageSignature(byte[] bytes, int offset, out int estimatedLength)
    {
        estimatedLength = 0;
        if (offset + 3 > bytes.Length)
        {
            return false;
        }

        // PNG: 89 50 4E 47 0D 0A 1A 0A
        if (offset + 8 <= bytes.Length
            && bytes[offset] == 0x89 && bytes[offset + 1] == 0x50
            && bytes[offset + 2] == 0x4E && bytes[offset + 3] == 0x47)
        {
            estimatedLength = bytes.Length - offset;
            return true;
        }

        // BMP: BM
        if (bytes[offset] == 0x42 && bytes[offset + 1] == 0x4D)
        {
            var fileSize = BitConverter.ToInt32(bytes, offset + 2);
            estimatedLength = fileSize > 0 && offset + fileSize <= bytes.Length
                ? fileSize
                : bytes.Length - offset;
            return true;
        }

        // JPEG: FF D8 FF
        if (bytes[offset] == 0xFF && bytes[offset + 1] == 0xD8 && bytes[offset + 2] == 0xFF)
        {
            estimatedLength = bytes.Length - offset;
            return true;
        }

        return false;
    }

    /// <summary>
    /// 读取条目偏移 0x38 起的 UTF-16 哈希串。
    /// </summary>
    private static string ReadHashText(byte[] bytes, int entryStart)
    {
        var start = entryStart + 0x38;
        var length = 32;
        if (start + length > bytes.Length)
        {
            length = bytes.Length - start;
        }

        var raw = Encoding.Unicode.GetString(bytes, start, length);
        var clean = new string(raw.TakeWhile(c => c != '\0')
            .Where(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F'))
            .ToArray());
        return clean.Trim();
    }

    /// <summary>
    /// 从文件名提取类别段（尺寸或 sr/wide 等）。
    /// </summary>
    private static string ExtractCategory(string fileName)
    {
        var body = Path.GetFileNameWithoutExtension(fileName);
        var prefix = "iconcache_";
        if (body.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return body[prefix.Length..];
        }

        return body;
    }

    /// <summary>
    /// 依据字节签名判定图像格式。
    /// </summary>
    private static ImageFormatKind DetectFormat(byte[] data)
    {
        if (data.Length >= 4 && data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E)
        {
            return ImageFormatKind.Png;
        }

        if (data.Length >= 2 && data[0] == 0x42 && data[1] == 0x4D)
        {
            return ImageFormatKind.Bmp;
        }

        if (data.Length >= 3 && data[0] == 0xFF && data[1] == 0xD8)
        {
            return ImageFormatKind.Jpeg;
        }

        return ImageFormatKind.Unknown;
    }
}
