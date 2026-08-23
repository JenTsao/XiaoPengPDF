using System.Collections.ObjectModel;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using XiaoPengPDF.Core.Enums;
using XiaoPengPDF.Core.Interfaces;
using XiaoPengPDF.Core.Models;
using XiaoPengPDF.Services;
using XiaoPengPDF.Utils;
using XiaoPengPDF.Infrastructure.Logging;

namespace XiaoPengPDF.ViewModels;

public partial class PdfViewerViewModel : ViewModelBase
{
    private readonly PdfDocumentService _documentService;
    private PdfFitMode _fitMode = PdfFitMode.FitWidth;
    private double _availableWidth = 800;
    private double _availableHeight = 600;

    /// <summary>递增令牌：丢弃过期的后台渲染结果（翻页/缩放/窗口调整后旧任务作废）。</summary>
    private int _renderToken;

    private DispatcherTimer? _resizeDebounce;
    private bool _isSyncingScroll = false;

    [ObservableProperty]
    private PdfScrollMode _scrollMode = PdfScrollMode.SinglePage;

    public bool IsSinglePageMode => ScrollMode == PdfScrollMode.SinglePage;
    public bool IsContinuousMode => ScrollMode == PdfScrollMode.Continuous;
    public bool IsTwoPageMode => ScrollMode == PdfScrollMode.TwoPage;
    public bool IsTwoPageContinuousMode => ScrollMode == PdfScrollMode.TwoPageContinuous;
    public bool IsBookMode => ScrollMode == PdfScrollMode.Book;
    public bool IsHorizontalContinuousMode => ScrollMode == PdfScrollMode.HorizontalContinuous;

    partial void OnScrollModeChanged(PdfScrollMode value)
    {
        OnPropertyChanged(nameof(IsSinglePageMode));
        OnPropertyChanged(nameof(IsContinuousMode));
        OnPropertyChanged(nameof(IsTwoPageMode));
        OnPropertyChanged(nameof(IsTwoPageContinuousMode));
        OnPropertyChanged(nameof(IsBookMode));
        OnPropertyChanged(nameof(IsHorizontalContinuousMode));
    }

    [ObservableProperty]
    private int _rotation = 0;

    [ObservableProperty]
    private PdfPageColorMode _colorMode = PdfPageColorMode.Default;

    [ObservableProperty]
    private IBrush _pageBackground = Brushes.White;

    [ObservableProperty]
    private IBrush _viewerBackground = new SolidColorBrush(Color.Parse("#525659"));

    [ObservableProperty]
    private double _zoom = 1.0;

    [ObservableProperty]
    private int _currentPage = 1;

    [ObservableProperty]
    private int _totalPages = 0;

    [ObservableProperty]
    private Bitmap? _currentPageImageSource;

    [ObservableProperty]
    private Bitmap? _secondPageImageSource;

    [ObservableProperty]
    private bool _hasSecondPage = false;

    [ObservableProperty]
    private int _secondPageNumber = 2;

    [ObservableProperty]
    private double _pageWidth;

    [ObservableProperty]
    private double _pageHeight;

    [ObservableProperty]
    private double _displayWidth;

    [ObservableProperty]
    private double _displayHeight;

    [ObservableProperty]
    private double _secondDisplayWidth;

    [ObservableProperty]
    private double _secondDisplayHeight;

    [ObservableProperty]
    private double _twoPageTotalWidth;

    [ObservableProperty]
    private bool _isDocumentLoaded = false;

    [ObservableProperty]
    private ObservableCollection<PdfPageItemViewModel> _pages = new();

    [ObservableProperty]
    private ObservableCollection<PdfSpreadItemViewModel> _spreads = new();

    public event EventHandler? RenderCompleted;
    public event EventHandler<int>? ScrollToPageRequested;

    public PdfViewerViewModel(PdfDocumentService documentService)
    {
        _documentService = documentService;
        UpdateColorThemeBrushes();
    }

    public void SetColorMode(PdfPageColorMode mode)
    {
        ColorMode = mode;
        UpdateColorThemeBrushes();
    }

    private void UpdateColorThemeBrushes()
    {
        switch (ColorMode)
        {
            case PdfPageColorMode.Sepia:
                PageBackground = new SolidColorBrush(Color.Parse("#FDF6E3"));
                ViewerBackground = new SolidColorBrush(Color.Parse("#3C3836"));
                break;
            case PdfPageColorMode.Green:
                PageBackground = new SolidColorBrush(Color.Parse("#EBF5EA"));
                ViewerBackground = new SolidColorBrush(Color.Parse("#384838"));
                break;
            case PdfPageColorMode.Night:
                PageBackground = new SolidColorBrush(Color.Parse("#282C34"));
                ViewerBackground = new SolidColorBrush(Color.Parse("#1E2227"));
                break;
            case PdfPageColorMode.Default:
            default:
                PageBackground = Brushes.White;
                ViewerBackground = new SolidColorBrush(Color.Parse("#525659"));
                break;
        }
    }

    public void RotateClockwise()
    {
        Rotation = (Rotation + 90) % 360;
        _documentService.PageCache.Clear();
        UpdateAllPageDisplaySizes();
        RequestRender();
    }

    public void RotateCounterClockwise()
    {
        Rotation = (Rotation + 270) % 360;
        _documentService.PageCache.Clear();
        UpdateAllPageDisplaySizes();
        RequestRender();
    }

    public void SetAvailableSize(double width, double height)
    {
        if (width <= 0 || height <= 0)
            return;

        bool sizeChanged = Math.Abs(_availableWidth - width) > 0.5 || Math.Abs(_availableHeight - height) > 0.5;
        _availableWidth = width;
        _availableHeight = height;

        if (_fitMode != PdfFitMode.Custom && sizeChanged && IsDocumentLoaded)
        {
            RestartResizeDebounce();
        }
    }

    public void LoadDocument(PdfDocumentService documentService)
    {
        if (documentService.CurrentDocument == null) return;
        if (documentService.CurrentDocument.PageCount == 0) return;

        IsDocumentLoaded = true;
        TotalPages = documentService.CurrentDocument.PageCount;
        _fitMode = PdfFitMode.FitWidth;
        Zoom = 1.0;
        CurrentPage = 1;
        Rotation = 0;

        InitializePagesAndSpreads(documentService.CurrentDocument);
        RequestRender();
    }

    private void InitializePagesAndSpreads(IPdfDocument doc)
    {
        Pages.Clear();
        Spreads.Clear();

        for (int i = 0; i < doc.PageCount; i++)
        {
            var page = doc.GetPage(i);
            var item = new PdfPageItemViewModel
            {
                PageNumber = i + 1,
                PageIndex = i,
                OriginalWidth = Math.Max(page.Width, 1),
                OriginalHeight = Math.Max(page.Height, 1)
            };
            Pages.Add(item);
        }

        if (ScrollMode == PdfScrollMode.Book)
        {
            // 书籍模式：第 1 页独立居中封面，后续成对 (2,3), (4,5)...
            if (Pages.Count > 0)
            {
                Spreads.Add(new PdfSpreadItemViewModel
                {
                    SpreadIndex = 0,
                    LeftPage = Pages[0],
                    RightPage = null
                });
            }

            for (int i = 1; i < Pages.Count; i += 2)
            {
                var left = Pages[i];
                PdfPageItemViewModel? right = (i + 1 < Pages.Count) ? Pages[i + 1] : null;

                var spread = new PdfSpreadItemViewModel
                {
                    SpreadIndex = (i + 1) / 2,
                    LeftPage = left,
                    RightPage = right
                };
                Spreads.Add(spread);
            }
        }
        else
        {
            // 标准双页对开 Spreads 构造: (1,2), (3,4)...
            for (int i = 0; i < Pages.Count; i += 2)
            {
                var left = Pages[i];
                PdfPageItemViewModel? right = (i + 1 < Pages.Count) ? Pages[i + 1] : null;

                var spread = new PdfSpreadItemViewModel
                {
                    SpreadIndex = i / 2,
                    LeftPage = left,
                    RightPage = right
                };
                Spreads.Add(spread);
            }
        }

        UpdateAllPageDisplaySizes();
    }

    private void UpdateAllPageDisplaySizes()
    {
        if (_documentService.CurrentDocument == null) return;

        bool isRotated90or270 = (Rotation == 90 || Rotation == 270);

        double maxW = 1.0;
        double maxH = 1.0;
        foreach (var p in Pages)
        {
            double effectiveW = isRotated90or270 ? p.OriginalHeight : p.OriginalWidth;
            double effectiveH = isRotated90or270 ? p.OriginalWidth : p.OriginalHeight;
            if (effectiveW > maxW) maxW = effectiveW;
            if (effectiveH > maxH) maxH = effectiveH;
        }

        double scale = ComputeScale(maxW, maxH);

        foreach (var p in Pages)
        {
            double effectiveW = isRotated90or270 ? p.OriginalHeight : p.OriginalWidth;
            double effectiveH = isRotated90or270 ? p.OriginalWidth : p.OriginalHeight;
            p.DisplayWidth = Math.Max(1, Math.Ceiling(effectiveW * scale));
            p.DisplayHeight = Math.Max(1, Math.Ceiling(effectiveH * scale));
        }

        foreach (var s in Spreads)
        {
            s.UpdateDimensions();
        }
    }

    public void Reset()
    {
        _renderToken++;
        IsDocumentLoaded = false;
        TotalPages = 0;

        CurrentPageImageSource?.Dispose();
        CurrentPageImageSource = null;

        SecondPageImageSource?.Dispose();
        SecondPageImageSource = null;

        foreach (var p in Pages)
        {
            p.DisposeImage();
        }
        Pages.Clear();
        Spreads.Clear();

        CurrentPage = 1;
        Rotation = 0;
        DisplayWidth = 0;
        DisplayHeight = 0;
        SecondDisplayWidth = 0;
        SecondDisplayHeight = 0;
        PageWidth = 0;
        PageHeight = 0;
    }

    public void SetScrollMode(PdfScrollMode mode)
    {
        if (ScrollMode == mode) return;

        ScrollMode = mode;
        if (_documentService.CurrentDocument != null)
        {
            InitializePagesAndSpreads(_documentService.CurrentDocument);
        }

        if (_fitMode != PdfFitMode.Custom)
        {
            Zoom = ComputeScale();
        }
        UpdateAllPageDisplaySizes();
        RequestRender();

        if (ScrollMode == PdfScrollMode.Continuous ||
            ScrollMode == PdfScrollMode.TwoPageContinuous ||
            ScrollMode == PdfScrollMode.HorizontalContinuous)
        {
            ScrollToPageRequested?.Invoke(this, CurrentPage);
        }
    }

    public void SetZoom(double zoom)
    {
        Zoom = Math.Clamp(zoom, 0.1, 5.0);
        _fitMode = PdfFitMode.Custom;
        UpdateAllPageDisplaySizes();
        RequestRender();
    }

    public void ZoomBy(int percentSteps)
    {
        if (!IsDocumentLoaded) return;
        int targetPercent = (int)Math.Round(Zoom * 100 / 10.0) * 10 + percentSteps * 10;
        SetZoom(targetPercent / 100.0);
    }

    public void SetFitMode(PdfFitMode fitMode)
    {
        _fitMode = fitMode;
        if (fitMode != PdfFitMode.Custom)
        {
            Zoom = ComputeScale();
        }
        UpdateAllPageDisplaySizes();
        RequestRender();
    }

    public void GoToPage(int pageNumber)
    {
        if (_documentService.CurrentDocument == null || !IsDocumentLoaded) return;

        int clamped = Math.Clamp(pageNumber, 1, _documentService.CurrentDocument.PageCount);
        CurrentPage = clamped;

        if (ScrollMode == PdfScrollMode.Continuous ||
            ScrollMode == PdfScrollMode.TwoPageContinuous ||
            ScrollMode == PdfScrollMode.HorizontalContinuous)
        {
            if (!_isSyncingScroll)
            {
                ScrollToPageRequested?.Invoke(this, clamped);
            }
        }
        else
        {
            RequestRender();
        }
    }

    public void ReportVisiblePageFromScroll(int pageNumber)
    {
        if (CurrentPage == pageNumber) return;

        _isSyncingScroll = true;
        try
        {
            CurrentPage = Math.Clamp(pageNumber, 1, TotalPages);
        }
        finally
        {
            _isSyncingScroll = false;
        }
    }

    public void UpdateContinuousVisibleRange(int startPageIndex, int endPageIndex)
    {
        if (_documentService.CurrentDocument == null || !IsDocumentLoaded) return;

        int token = _renderToken;
        int start = Math.Max(0, startPageIndex);
        int end = Math.Min(Pages.Count - 1, endPageIndex);

        // 渲染视口内可见页
        for (int i = start; i <= end; i++)
        {
            var pageItem = Pages[i];
            if (!pageItem.IsLoaded || pageItem.PageImageSource == null)
            {
                _ = RenderSinglePageItemAsync(pageItem, token);
            }
        }

        // 卸载远离视口的页面内存
        int unloadThreshold = 6;
        for (int i = 0; i < Pages.Count; i++)
        {
            if (i < start - unloadThreshold || i > end + unloadThreshold)
            {
                if (Pages[i].IsLoaded)
                {
                    Pages[i].DisposeImage();
                }
            }
        }

        // 智能预加载视口后方 2 页到缓存
        PreloadAdjacentPages(end + 1, Math.Min(Pages.Count - 1, end + 3));
    }

    private void PreloadAdjacentPages(int start, int end)
    {
        if (_documentService.CurrentDocument == null) return;
        var doc = _documentService.CurrentDocument;
        var renderer = _documentService.Renderer;
        var cache = _documentService.PageCache;
        int rot = Rotation;

        for (int i = start; i <= end; i++)
        {
            if (i < 0 || i >= Pages.Count) continue;
            int pageIndex = i;
            var pageItem = Pages[i];
            int w = (int)pageItem.DisplayWidth;
            int h = (int)pageItem.DisplayHeight;

            if (!cache.TryGet(pageIndex, w, h, rot, out _))
            {
                Task.Run(() =>
                {
                    try
                    {
                        var img = renderer.RenderPage(doc, pageIndex, w, h, 1.0, rot);
                        cache.Add(pageIndex, w, h, rot, img);
                    }
                    catch
                    {
                    }
                });
            }
        }
    }

    private async Task RenderSinglePageItemAsync(PdfPageItemViewModel item, int token)
    {
        var doc = _documentService.CurrentDocument;
        if (doc == null) return;

        var renderer = _documentService.Renderer;
        var cache = _documentService.PageCache;
        int pageIndex = item.PageIndex;
        int w = (int)Math.Max(1, item.DisplayWidth);
        int h = (int)Math.Max(1, item.DisplayHeight);
        int rot = Rotation;

        RenderedPageImage? renderedImage;
        if (!cache.TryGet(pageIndex, w, h, rot, out renderedImage))
        {
            try
            {
                renderedImage = await Task.Run(() => renderer.RenderPage(doc, pageIndex, w, h, 1.0, rot));
                cache.Add(pageIndex, w, h, rot, renderedImage);
            }
            catch (Exception ex)
            {
                LoggingService.Error($"Failed to render continuous page {pageIndex + 1}", ex);
                return;
            }
        }

        if (token != Volatile.Read(ref _renderToken) || renderedImage == null) return;

        try
        {
            var bitmap = BitmapFactory.FromRgbaBytes(renderedImage.Pixels, renderedImage.Width, renderedImage.Height);
            var old = item.PageImageSource;
            item.PageImageSource = bitmap;
            item.IsLoaded = true;
            old?.Dispose();
        }
        catch (Exception ex)
        {
            LoggingService.Error($"Failed to create bitmap for page {pageIndex + 1}", ex);
        }
    }

    private void RequestRender()
    {
        var doc = _documentService.CurrentDocument;
        if (doc == null || doc.PageCount == 0) return;

        int token = ++_renderToken;
        UpdateAllPageDisplaySizes();

        if (ScrollMode == PdfScrollMode.Continuous ||
            ScrollMode == PdfScrollMode.TwoPageContinuous ||
            ScrollMode == PdfScrollMode.HorizontalContinuous)
        {
            RenderCompleted?.Invoke(this, EventArgs.Empty);
            return;
        }

        int pageIndex = CurrentPage - 1;
        var renderer = _documentService.Renderer;
        var cache = _documentService.PageCache;

        if (ScrollMode == PdfScrollMode.SinglePage)
        {
            _ = ApplySinglePageRenderAsync(doc, renderer, cache, token, pageIndex);
        }
        else if (ScrollMode == PdfScrollMode.TwoPage || ScrollMode == PdfScrollMode.Book)
        {
            _ = ApplyTwoPageRenderAsync(doc, renderer, cache, token, pageIndex);
        }
    }

    private async Task ApplySinglePageRenderAsync(
        IPdfDocument doc, IPdfRenderer renderer, PdfPageCache cache, int token, int pageIndex)
    {
        var page = doc.GetPage(pageIndex);
        bool isRot = (Rotation == 90 || Rotation == 270);
        double pw = isRot ? Math.Max(page.Height, 1) : Math.Max(page.Width, 1);
        double ph = isRot ? Math.Max(page.Width, 1) : Math.Max(page.Height, 1);
        double scale = ComputeScale(pw, ph);

        int w = Math.Max(1, (int)Math.Ceiling(pw * scale));
        int h = Math.Max(1, (int)Math.Ceiling(ph * scale));
        int rot = Rotation;

        PageWidth = pw;
        PageHeight = ph;
        DisplayWidth = w;
        DisplayHeight = h;

        RenderedPageImage? renderedImage;
        if (!cache.TryGet(pageIndex, w, h, rot, out renderedImage))
        {
            try
            {
                renderedImage = await Task.Run(() => renderer.RenderPage(doc, pageIndex, w, h, 1.0, rot));
                cache.Add(pageIndex, w, h, rot, renderedImage);
            }
            catch (Exception ex)
            {
                LoggingService.Error($"Failed to render page {pageIndex + 1}", ex);
                return;
            }
        }

        if (token != Volatile.Read(ref _renderToken) || renderedImage == null) return;

        try
        {
            var newBitmap = BitmapFactory.FromRgbaBytes(renderedImage.Pixels, renderedImage.Width, renderedImage.Height);
            var old = CurrentPageImageSource;
            CurrentPageImageSource = newBitmap;
            old?.Dispose();
            RenderCompleted?.Invoke(this, EventArgs.Empty);

            // 智能预加载前后页
            PreloadAdjacentPages(pageIndex - 1, pageIndex + 2);
        }
        catch (Exception ex)
        {
            LoggingService.Error("Failed to create page bitmap", ex);
        }
    }

    private async Task ApplyTwoPageRenderAsync(
        IPdfDocument doc, IPdfRenderer renderer, PdfPageCache cache, int token, int pageIndex)
    {
        bool isRot = (Rotation == 90 || Rotation == 270);
        int rot = Rotation;

        int leftIdx;
        int rightIdx;
        bool hasRight;

        if (ScrollMode == PdfScrollMode.Book && pageIndex == 0)
        {
            // 书籍模式第 1 页为独立封面居中
            leftIdx = 0;
            rightIdx = -1;
            hasRight = false;
        }
        else if (ScrollMode == PdfScrollMode.Book)
        {
            // 书籍模式从第 2 页开始成对 (1-2, 3-4, 5-6 等 0-based 索引)
            leftIdx = (pageIndex % 2 == 1) ? pageIndex : pageIndex - 1;
            rightIdx = leftIdx + 1;
            hasRight = rightIdx < doc.PageCount;
        }
        else
        {
            // 标准双页对开
            leftIdx = (pageIndex % 2 == 0) ? pageIndex : pageIndex - 1;
            rightIdx = leftIdx + 1;
            hasRight = rightIdx < doc.PageCount;
        }

        var leftPage = doc.GetPage(leftIdx);
        double lpw = isRot ? Math.Max(leftPage.Height, 1) : Math.Max(leftPage.Width, 1);
        double lph = isRot ? Math.Max(leftPage.Width, 1) : Math.Max(leftPage.Height, 1);

        double rpw = 1, rph = 1;
        if (hasRight)
        {
            var rightPage = doc.GetPage(rightIdx);
            rpw = isRot ? Math.Max(rightPage.Height, 1) : Math.Max(rightPage.Width, 1);
            rph = isRot ? Math.Max(rightPage.Width, 1) : Math.Max(rightPage.Height, 1);
        }

        double totalOriginalWidth = lpw + (hasRight ? rpw : 0);
        double maxOriginalHeight = Math.Max(lph, rph);
        double scale = ComputeScale(totalOriginalWidth, maxOriginalHeight);

        int lw = Math.Max(1, (int)Math.Ceiling(lpw * scale));
        int lh = Math.Max(1, (int)Math.Ceiling(lph * scale));
        int rw = hasRight ? Math.Max(1, (int)Math.Ceiling(rpw * scale)) : 0;
        int rh = hasRight ? Math.Max(1, (int)Math.Ceiling(rph * scale)) : 0;

        DisplayWidth = lw;
        DisplayHeight = lh;
        SecondDisplayWidth = rw;
        SecondDisplayHeight = rh;
        HasSecondPage = hasRight;
        SecondPageNumber = rightIdx + 1;
        TwoPageTotalWidth = lw + (hasRight ? rw + 16 : 0);

        // 渲染左页
        RenderedPageImage? leftImg;
        if (!cache.TryGet(leftIdx, lw, lh, rot, out leftImg))
        {
            try
            {
                leftImg = await Task.Run(() => renderer.RenderPage(doc, leftIdx, lw, lh, 1.0, rot));
                cache.Add(leftIdx, lw, lh, rot, leftImg);
            }
            catch (Exception ex)
            {
                LoggingService.Error($"Failed to render left page {leftIdx + 1}", ex);
                return;
            }
        }

        // 渲染右页
        RenderedPageImage? rightImg = null;
        if (hasRight)
        {
            if (!cache.TryGet(rightIdx, rw, rh, rot, out rightImg))
            {
                try
                {
                    rightImg = await Task.Run(() => renderer.RenderPage(doc, rightIdx, rw, rh, 1.0, rot));
                    cache.Add(rightIdx, rw, rh, rot, rightImg);
                }
                catch (Exception ex)
                {
                    LoggingService.Error($"Failed to render right page {rightIdx + 1}", ex);
                }
            }
        }

        if (token != Volatile.Read(ref _renderToken)) return;

        try
        {
            if (leftImg != null)
            {
                var leftBmp = BitmapFactory.FromRgbaBytes(leftImg.Pixels, leftImg.Width, leftImg.Height);
                var oldL = CurrentPageImageSource;
                CurrentPageImageSource = leftBmp;
                oldL?.Dispose();
            }

            if (rightImg != null)
            {
                var rightBmp = BitmapFactory.FromRgbaBytes(rightImg.Pixels, rightImg.Width, rightImg.Height);
                var oldR = SecondPageImageSource;
                SecondPageImageSource = rightBmp;
                oldR?.Dispose();
            }
            else
            {
                var oldR = SecondPageImageSource;
                SecondPageImageSource = null;
                oldR?.Dispose();
            }

            RenderCompleted?.Invoke(this, EventArgs.Empty);

            if (hasRight)
            {
                PreloadAdjacentPages(rightIdx + 1, rightIdx + 4);
            }
        }
        catch (Exception ex)
        {
            LoggingService.Error("Failed to create two-page bitmaps", ex);
        }
    }

    private void RestartResizeDebounce()
    {
        if (_resizeDebounce == null)
        {
            _resizeDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
            _resizeDebounce.Tick += OnResizeDebounceTick;
        }
        _resizeDebounce.Stop();
        _resizeDebounce.Start();
    }

    private void OnResizeDebounceTick(object? sender, EventArgs e)
    {
        _resizeDebounce?.Stop();
        if (_fitMode != PdfFitMode.Custom)
        {
            Zoom = ComputeScale();
            UpdateAllPageDisplaySizes();
            RequestRender();
        }
    }

    private double ComputeScale()
    {
        double pw = Math.Max(PageWidth, 600);
        double ph = Math.Max(PageHeight, 800);
        if (Pages.Count > 0)
        {
            int idx = Math.Clamp(CurrentPage - 1, 0, Pages.Count - 1);
            bool isRot = (Rotation == 90 || Rotation == 270);
            pw = isRot ? Pages[idx].OriginalHeight : Pages[idx].OriginalWidth;
            ph = isRot ? Pages[idx].OriginalWidth : Pages[idx].OriginalHeight;
        }
        return ComputeScale(pw, ph);
    }

    private double ComputeScale(double pageW, double pageH)
    {
        if (pageW <= 0 || pageH <= 0) return Zoom;

        double availW = Math.Max(_availableWidth - 32, 100);
        double availH = Math.Max(_availableHeight - 32, 100);

        if (ScrollMode == PdfScrollMode.TwoPage ||
            ScrollMode == PdfScrollMode.TwoPageContinuous ||
            ScrollMode == PdfScrollMode.Book)
        {
            return _fitMode switch
            {
                PdfFitMode.FitWidth => Math.Max(availW / (pageW * 2), 0.05),
                PdfFitMode.FitHeight => Math.Max(availH / pageH, 0.05),
                PdfFitMode.FitPage => Math.Max(Math.Min(availW / (pageW * 2), availH / pageH), 0.05),
                _ => Math.Clamp(Zoom, 0.1, 5.0)
            };
        }

        return _fitMode switch
        {
            PdfFitMode.FitWidth => Math.Max(availW / pageW, 0.05),
            PdfFitMode.FitHeight => Math.Max(availH / pageH, 0.05),
            PdfFitMode.FitPage => Math.Max(Math.Min(availW / pageW, availH / pageH), 0.05),
            _ => Math.Clamp(Zoom, 0.1, 5.0)
        };
    }
}
