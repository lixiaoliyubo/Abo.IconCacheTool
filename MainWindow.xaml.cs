using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Abo.IconCacheTool.Models;
using Abo.IconCacheTool.Services;
using Microsoft.Win32;

namespace Abo.IconCacheTool;

/// <summary>
/// 主窗口：加载 iconcache 目录、展示缩略图并支持部分/全部导出。
/// </summary>
public partial class MainWindow : Window
{
    private readonly ObservableModelList _items = new();
    private readonly List<IconItemViewModel> _allItems = new();
    private string _cacheDirectory = "";
    private readonly List<string> _extraFiles = new();
    private const string AllCategories = "全部尺寸";

    /// <summary>
    /// 初始化主窗口并默认指向当前用户的 Explorer 缓存目录。
    /// </summary>
    public MainWindow()
    {
        InitializeComponent();
        Gallery.ItemsSource = _items;

        var defaultDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft", "Windows", "Explorer");
        if (Directory.Exists(defaultDir))
        {
            _cacheDirectory = defaultDir;
        }

        Loaded += OnWindowLoaded;
    }

    /// <summary>
    /// 窗口就绪后再后台加载缓存，避免阻塞句柄注册。
    /// </summary>
    private void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        System.Diagnostics.Debug.WriteLine("MainWindow loaded");
        if (!string.IsNullOrEmpty(_cacheDirectory))
        {
            _ = LoadAsync();
        }
    }

    /// <summary>
    /// 打开目录选择对话框并重新加载。
    /// </summary>
    private void OnBrowseClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "选择 iconcache_*.db 所在目录",
            InitialDirectory = Directory.Exists(_cacheDirectory) ? _cacheDirectory : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
        };

        if (dialog.ShowDialog() == true)
        {
            _cacheDirectory = dialog.FolderName;
            _ = LoadAsync();
        }
    }

    /// <summary>
    /// 追加选择单个或多个 db 文件。
    /// </summary>
    private void OnAddFilesClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择 iconcache_*.db 文件",
            Filter = "图标缓存 (*.db)|*.db|所有文件 (*.*)|*.*",
            Multiselect = true
        };

        if (dialog.ShowDialog() == true)
        {
            foreach (var file in dialog.FileNames)
            {
                if (!_extraFiles.Contains(file, StringComparer.OrdinalIgnoreCase))
                {
                    _extraFiles.Add(file);
                }
            }

            _ = LoadAsync();
        }
    }

    /// <summary>
    /// 重新解析当前目录与追加文件。
    /// </summary>
    private void OnRefreshClick(object sender, RoutedEventArgs e)
    {
        _ = LoadAsync();
    }

    /// <summary>
    /// 全选/取消全选联动（只作用于当前筛选可见的条目）。
    /// </summary>
    private void OnSelectAllChanged(object sender, RoutedEventArgs e)
    {
        var select = SelectAllCheck.IsChecked == true;
        foreach (var item in _items)
        {
            item.IsSelected = select;
        }
    }

    /// <summary>
    /// 尺寸类别下拉切换，按类别过滤画廊。
    /// </summary>
    private void OnSizeFilterChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        ApplyFilter();
    }

    /// <summary>
    /// 依据当前下拉选中项刷新画廊可见条目与计数。
    /// </summary>
    private void ApplyFilter()
    {
        var selected = SizeFilter.SelectedItem as string;
        var filtered = selected == null || selected == AllCategories
            ? _allItems
            : _allItems.Where(i => i.Entry.Category == selected).ToList();

        _items.Clear();
        foreach (var item in filtered)
        {
            _items.Add(item);
        }

        CountText.Text = $"共 {_items.Count} 个图标";
    }

    /// <summary>
    /// 导出勾选条目。
    /// </summary>
    private void OnExportSelectedClick(object sender, RoutedEventArgs e)
    {
        var selected = _items.Where(i => i.IsSelected).ToList();
        if (selected.Count == 0)
        {
            MessageBox.Show("当前没有勾选任何图标。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        Export(selected);
    }

    /// <summary>
    /// 导出全部条目。
    /// </summary>
    private void OnExportAllClick(object sender, RoutedEventArgs e)
    {
        if (_items.Count == 0)
        {
            MessageBox.Show("当前没有可导出的图标。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        Export(_items.ToList());
    }

    /// <summary>
    /// 弹出目录框并执行导出，回写状态。
    /// </summary>
    private void Export(List<IconItemViewModel> items)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "选择导出目录",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop)
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var format = FormatIco.IsChecked == true ? ExportFormat.Ico : ExportFormat.Png;
        var entries = items.Select(i => i.Entry).ToList();
        var count = IconExportService.Export(entries, dialog.FolderName, format);
        StatusText.Text = $"已导出 {count} 个图标到：{dialog.FolderName}";
        MessageBox.Show($"成功导出 {count} 个图标。", "完成", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    /// <summary>
    /// 后台解析目录与追加文件并填充画廊。
    /// </summary>
    private async Task LoadAsync()
    {
        StatusText.Text = "正在解析缓存…";
        _items.Clear();

        var entries = await Task.Run(() =>
        {
            var list = new List<CacheIconEntry>();
            if (Directory.Exists(_cacheDirectory))
            {
                list.AddRange(IconCacheParser.ParseDirectory(_cacheDirectory));
            }

            foreach (var file in _extraFiles)
            {
                try
                {
                    list.AddRange(IconCacheParser.ParseFile(file));
                }
                catch
                {
                    // 单个文件读取失败跳过。
                }
            }

            return list;
        });

        _allItems.Clear();
        foreach (var entry in entries)
        {
            _allItems.Add(new IconItemViewModel(entry));
        }

        // 填充尺寸类别下拉，数字段按数值排序，非数字段排最后。
        var categories = _allItems.Select(i => i.Entry.Category)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => int.TryParse(c, out var n) ? n : int.MaxValue)
            .ToList();

        SizeFilter.Items.Clear();
        SizeFilter.Items.Add(AllCategories);
        foreach (var category in categories)
        {
            SizeFilter.Items.Add(category);
        }
        SizeFilter.SelectedIndex = 0;

        ApplyFilter();
        var source = _extraFiles.Count > 0 ? $"目录 + {_extraFiles.Count} 个附加文件" : _cacheDirectory;
        StatusText.Text = Directory.Exists(_cacheDirectory) ? $"来源：{source}" : "目录不可用";
        SelectAllCheck.IsChecked = false;
    }

    /// <summary>
    /// 画廊绑定的视图模型列表。
    /// </summary>
    private sealed class ObservableModelList : ObservableCollection<IconItemViewModel>
    {
    }
}
