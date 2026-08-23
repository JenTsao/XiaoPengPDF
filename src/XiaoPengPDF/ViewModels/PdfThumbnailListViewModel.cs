using System.Collections.ObjectModel;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using XiaoPengPDF.Services;
using XiaoPengPDF.Utils;
using XiaoPengPDF.Infrastructure.Logging;

namespace XiaoPengPDF.ViewModels;

public partial class PdfThumbnailViewModel : ViewModelBase
{
    [ObservableProperty]
    private int _pageNumber;

    [ObservableProperty]
    private Bitmap? _thumbnailBitmap;

    [ObservableProperty]
    private bool _isSelected;
}

public partial class PdfThumbnailListViewModel : ViewModelBase
{
    private readonly PdfDocumentService _documentService;
    private readonly System.Action<int>? _onPageSelected;

    /// <summary>递增令牌：切换文档后丢弃旧文档的缩略图渲染结果。</summary>
    private int _loadToken;

    [ObservableProperty]
    private ObservableCollection<PdfThumbnailViewModel> _thumbnails = new();

    [ObservableProperty]
    private int _selectedPage = -1;

    public PdfThumbnailListViewModel(PdfDocumentService documentService, System.Action<int>? onPageSelected = null)
    {
        _documentService = documentService;
        _onPageSelected = onPageSelected;
    }

    /// <summary>
    /// 异步生成缩略图：先放置占位项立即显示，再在后台逐页渲染（pdfium 调用串行化）。
    /// 原实现在 UI 线程同步渲染所有页面，大文档直接冻结窗口。
    /// </summary>
    public void LoadDocument(PdfDocumentService documentService)
    {
        if (documentService.CurrentDocument == null) return;

        int token = ++_loadToken;
        int pageCount = documentService.CurrentDocument.PageCount;

        Thumbnails.Clear();
        for (int i = 0; i < pageCount; i++)
        {
            Thumbnails.Add(new PdfThumbnailViewModel { PageNumber = i + 1 });
        }

        var doc = documentService.CurrentDocument;
        var renderer = documentService.Renderer;

        Task.Run(() =>
        {
            const int ThumbWidth = 150, ThumbHeight = 200;
            for (int i = 0; i < pageCount; i++)
            {
                if (token != Volatile.Read(ref _loadToken))
                    return; // 文档已切换

                try
                {
                    var image = renderer.RenderThumbnail(doc, i, ThumbWidth, ThumbHeight);
                    var bitmap = BitmapFactory.FromRgbaBytes(image.Pixels, image.Width, image.Height);

                    int pageIndex = i;
                    Dispatcher.UIThread.Post(() =>
                    {
                        if (token != Volatile.Read(ref _loadToken) || pageIndex >= Thumbnails.Count)
                            return;

                        var vm = Thumbnails[pageIndex];
                        var old = vm.ThumbnailBitmap;
                        vm.ThumbnailBitmap = bitmap;
                        old?.Dispose();
                    });
                }
                catch (Exception ex)
                {
                    LoggingService.Error($"Failed to render thumbnail for page {i + 1}", ex);
                }
            }
        });
    }

    public void Reset()
    {
        _loadToken++;
        foreach (var t in Thumbnails)
        {
            t.ThumbnailBitmap?.Dispose();
        }
        Thumbnails.Clear();
        SelectedPage = -1;
    }

    /// <summary>缩略图被点击时调用（由视图 Tapped 事件转发）。</summary>
    public void SelectThumbnail(PdfThumbnailViewModel? item)
    {
        if (item == null)
            return;

        SelectedPage = item.PageNumber;
    }

    partial void OnSelectedPageChanged(int value)
    {
        foreach (var t in Thumbnails)
        {
            t.IsSelected = t.PageNumber == value;
        }

        if (value >= 1 && _onPageSelected != null)
        {
            _onPageSelected(value);
        }
    }
}
