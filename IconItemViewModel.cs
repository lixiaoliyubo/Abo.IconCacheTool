using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Abo.IconCacheTool.Models;

namespace Abo.IconCacheTool;

/// <summary>
/// 画廊中单枚图标的绑定视图模型。
/// </summary>
public sealed class IconItemViewModel : System.ComponentModel.INotifyPropertyChanged
{
    private bool _isSelected;

    /// <summary>
    /// 构造视图模型并解码缩略图。
    /// </summary>
    public IconItemViewModel(CacheIconEntry entry)
    {
        Entry = entry;
        Thumbnail = Decode(entry.ImageData);
        DisplayText = entry.Width > 0 && entry.Height > 0
            ? $"{entry.Category} · {entry.Width}×{entry.Height}"
            : entry.Category;

        // 缩略图框按原始尺寸计算，避免把 16/32/48 的小图强行放大到 84px 造成模糊。
        var raw = Thumbnail is BitmapSource bs ? bs.PixelWidth : entry.Width;
        var rawH = Thumbnail is BitmapSource bsh ? bsh.PixelHeight : entry.Height;
        var max = 84;
        if (raw <= 0 || rawH <= 0)
        {
            DisplayWidth = max;
            DisplayHeight = max;
        }
        else
        {
            var scale = Math.Min(1.0, max / (double)Math.Max(raw, rawH));
            DisplayWidth = Math.Max(16, (int)Math.Round(raw * scale));
            DisplayHeight = Math.Max(16, (int)Math.Round(rawH * scale));
        }
    }

    /// <summary>
    /// 原始缓存条目。
    /// </summary>
    public CacheIconEntry Entry { get; }

    /// <summary>
    /// 缩略图图像源。
    /// </summary>
    public ImageSource? Thumbnail { get; }

    /// <summary>
    /// 画廊底部展示文字。
    /// </summary>
    public string DisplayText { get; }

    /// <summary>
    /// 缩略图显示宽度（按原始比例，不放大）。
    /// </summary>
    public int DisplayWidth { get; }

    /// <summary>
    /// 缩略图显示高度（按原始比例，不放大）。
    /// </summary>
    public int DisplayHeight { get; }

    /// <summary>
    /// 是否勾选（用于部分导出）。
    /// </summary>
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            _isSelected = value;
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(IsSelected)));
        }
    }

    /// <inheritdoc />
    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// 解码图像字节：保留原始像素格式不预转换，再用高质量重采样生成缩略图。
    /// </summary>
    private static ImageSource? Decode(byte[] imageData)
    {
        try
        {
            var decoder = BitmapFrame.Create(
                new MemoryStream(imageData),
                BitmapCreateOptions.PreservePixelFormat,
                BitmapCacheOption.OnLoad);

            // 原始尺寸不超过 84 时直接返回原帧，避免二次缩放；否则高质量缩小。
            if (decoder.PixelWidth <= 84 && decoder.PixelHeight <= 84)
            {
                return decoder;
            }

            var scale = 84.0 / Math.Max(decoder.PixelWidth, decoder.PixelHeight);
            var scaled = new TransformedBitmap(decoder, new ScaleTransform(scale, scale, 0, 0));
            scaled.Freeze();
            return scaled;
        }
        catch
        {
            return null;
        }
    }
}
