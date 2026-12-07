# Abo.IconCacheTool

> 查看并导出 Windows `iconcache_*.db` 中缓存图标的 WPF 小工具，支持画廊浏览、按尺寸筛选、勾选部分导出与全部导出。

![.NET 8](https://img.shields.io/badge/.NET-8.0-windows-blue)
![WPF](https://img.shields.io/badge/UI-WPF-2E7D32)
![License](https://img.shields.io/badge/License-MIT-yellow)

## 功能

- 默认读取当前用户缓存目录 `%LOCALAPPDATA%\Microsoft\Windows\Explorer`，也可手动选择目录或追加单个 `.db` 文件。
- 画廊网格展示所有解析出的图标，标注类别（16/32/48/256 等）与尺寸。
- 工具栏「尺寸」下拉按类别筛选（全部尺寸 / 16 / 32 / 48 / 256…），选项随实际解析到的类别动态生成，数字按大小排序；导出全部作用于当前筛选可见的条目。
- 勾选部分图标导出，或一键导出全部。
- 导出格式可选 **PNG** 或 **ICO**（ICO 内嵌 32bpp BGRA 的 PNG 压缩条目）。
- 对被 explorer 独占锁定的 db 文件以共享读方式打开，读取失败的单个文件自动跳过。

## 截图

![画廊界面](docs/screenshot.png)

## 运行环境

- Windows 10 / 11，.NET 8 Desktop Runtime。
- 源码为 WPF + .NET 8，`net8.0-windows`，无第三方依赖。

## 构建与发布

```powershell
dotnet build -c Release
dotnet publish -c Release -r win-x64 --self-contained false -o publish
```

产物在 `publish\Abo.IconCacheTool.exe`（框架依赖，需本机装有 .NET 8 桌面运行时）。

## 缓存文件格式（实测结论）

- 文件头与每个条目均以签名 `CMMM`（`43 4D 4D 4D`）开始；文件头 24 字节，条目紧随其后。
- 条目头关键偏移（相对条目起点）：

  | 偏移 | 含义 |
  |---|---|
  | +0x00 | `CMMM` 签名 |
  | +0x04 | 条目总大小 |
  | +0x08 | 8 字节缓存哈希 |
  | +0x1C | 图标宽度 |
  | +0x20 | 图标高度 |
  | +0x24 | 图像数据大小 |
  | +0x38 | UTF-16 十六进制哈希串（文件名用） |

- 图像数据位于条目尾部往前 `dataSize` 字节处；部分条目前存在前导零，解析时在条目范围内回退扫描图像签名。
- 图像编码：小尺寸（16/32/48）多为标准 **BMP**（`BM` + DIB 头，32bpp BGRA），大尺寸（256）为 **PNG**，个别为 JPEG。
- `iconcache_idx.db` 是索引文件，不含可直接提取的图标位图。

## 目录结构

```
Abo.IconCacheTool/
├── Models/CacheIconEntry.cs      # 图标条目模型与格式枚举
├── Services/IconCacheParser.cs   # db 解析（签名扫描 + 条目头 + 图像提取）
├── Services/IconExportService.cs  # PNG / ICO 导出
├── MainWindow.xaml(.cs)          # 画廊主窗口
├── IconItemViewModel.cs          # 画廊绑定视图模型
├── App.xaml(.cs)                 # 应用入口与异常日志
└── publish/                      # 发布产物
```

## 清晰度说明

- 缓存按尺寸分库（16/32/48/96/256/768…），工具显示的是缓存里已存的那张分辨率；刚清过缓存时大尺寸库为空，多数应用只进了 48 库，因此 48px 源图放大必然偏软，**这是缓存分辨率上限，工具无法凭空补出更高清版本**。
- 画廊解码用 `PreservePixelFormat` 保留原像素格式、不预转换；缩略图高质量重采样，按原始比例 1:1 显示，不把小图强行拉伸到统一尺寸。
- 同一哈希跨尺寸去重合并，只保留像素面积最大的一张（`DedupeByHash`），避免同一图标在 16/32/48 重复出现。
- 要拿真正高清原图，应直接从程序源文件（exe/msix/ico）提取资源，而不是读缓存；缓存条目只存哈希、不存原始路径。

## 已知限制

- 缓存条目只带哈希，不存原始文件路径，无法把图标反查到对应的快捷方式/exe。
- 损坏或已清空的条目可能解码失败，会在画廊中留空图。

## 仓库

- Gitee：https://gitee.com/lixiaoliyubo/Abo.IconCacheTool
- GitHub：https://github.com/lixiaoliyubo/Abo.IconCacheTool

## 许可

[MIT](LICENSE) © 2026 Abo.IconCacheTool
