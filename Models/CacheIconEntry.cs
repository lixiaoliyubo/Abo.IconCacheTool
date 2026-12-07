namespace Abo.IconCacheTool.Models;

/// <summary>
/// 缓存 db 中解析出的单个图标条目。
/// </summary>
public sealed class CacheIconEntry
{
    /// <summary>
    /// 所属缓存文件名（如 iconcache_48.db）。
    /// </summary>
    public required string SourceFile { get; init; }

    /// <summary>
    /// 缓存类别（取自文件名中的尺寸段，如 16/32/48/256）。
    /// </summary>
    public required string Category { get; init; }

    /// <summary>
    /// 条目在 db 文件中的字节偏移。
    /// </summary>
    public required long Offset { get; init; }

    /// <summary>
    /// 条目的唯一哈希串（UTF-16，缺省时为空）。
    /// </summary>
    public required string HashText { get; init; }

    /// <summary>
    /// 图标宽度（像素），解析失败为 0。
    /// </summary>
    public int Width { get; init; }

    /// <summary>
    /// 图标高度（像素），解析失败为 0。
    /// </summary>
    public int Height { get; init; }

    /// <summary>
    /// 图像数据字节数。
    /// </summary>
    public int DataSize { get; init; }

    /// <summary>
    /// 原始图像数据（BMP DIB 或 PNG 完整文件字节）。
    /// </summary>
    public required byte[] ImageData { get; init; }

    /// <summary>
    /// 图像编码格式依据签名判定。
    /// </summary>
    public required ImageFormatKind Format { get; init; }

    /// <summary>
    /// 界面勾选状态（不参与持久化）。
    /// </summary>
    public bool IsSelected { get; set; }

    /// <summary>
    /// 生成用于展示/导出的稳定文件名。
    /// </summary>
    public string BuildFileName(int index)
    {
        var size = Width > 0 && Height > 0 ? $"{Width}x{Height}" : $"{DataSize}b";
        var hash = string.IsNullOrWhiteSpace(HashText) ? $"entry{index:D4}" : HashText;
        var ext = Format == ImageFormatKind.Png ? "png" : "bmp";
        return $"{Category}_{hash}_{size}.{ext}";
    }
}

/// <summary>
/// 图标图像编码格式。
/// </summary>
public enum ImageFormatKind
{
    /// <summary>未识别。</summary>
    Unknown,

    /// <summary>标准 PNG 文件。</summary>
    Png,

    /// <summary>标准 BMP 文件（含 DIB 头）。</summary>
    Bmp,

    /// <summary>JPEG 文件。</summary>
    Jpeg,
}
