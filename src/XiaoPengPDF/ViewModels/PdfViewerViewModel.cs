using System.Collections.ObjectModel;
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

    partial void OnScrollModeChanged(PdfScrollMode value)
    {
        OnPropertyChanged(nameof(IsSinglePageMode));
        OnPropertyChanged(nameof(IsContinuousMode));
        OnPropertyChanged(nameof(IsTwoPageMode));
        OnPropertyChanged(nameof(IsTwoPageContinuousMode));
    }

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

        // 双页对开 Spreads 构造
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

        UpdateAllPageDisplaySizes();
    }

    private void UpdateAllPageDisplaySizes()
    {
        if (_documentService.CurrentDocument == null) return;

        double maxW = 1.0;
        double maxH = 1.0;
        foreach (var p in Pages)
        {
            if (p.OriginalWidth > maxW) maxW = p.OriginalWidth;
            if (p.OriginalHeight > maxH) maxH = p.OriginalHeight;
        }

        double scale = ComputeScale(maxW, maxH);

        foreach (var p in Pages)
        {
            p.DisplayWidth = Math.Max(1, Math.Ceiling(p.OriginalWidth * scale));
            p.DisplayHeight = Math.Max(1, Math.Ceiling(p.OriginalHeight * scale));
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
        if (_fitMode != PdfFitMode.Custom)
        {
            Zoom = ComputeScale();
        }
        UpdateAllPageDisplaySizes();
        RequestRender();

        if (ScrollMode == PdfScrollMode.Continuous || ScrollMode == PdfScrollMode.TwoPageContinuous)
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

        if (ScrollMode == PdfScrollMode.Continuous || ScrollMode == PdfScrollMode.TwoPageContinuous)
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

    /// <summary>
    /// 连续滚动过程中由视图报告当前位于视口中心或顶部的页码，避免反向触发滚动抖动。
    /// </summary>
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

        // 卸载远离视口的页面内存（保留上下 6 页缓存）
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

        for (int i = start; i <= end; i++)
        {
            if (i < 0 || i >= Pages.Count) continue;
            int pageIndex = i;
            var pageItem = Pages[i];
            int w = (int)pageItem.DisplayWidth;
            int h = (int)pageItem.DisplayHeight;

            if (!cache.TryGet(pageIndex, w, h, 0, out _))
            {
                Task.Run(() =>
                {
                    try
                    {
                        var img = renderer.RenderPage(doc, pageIndex, w, h, 1.0);
                        cache.Add(pageIndex, w, h, 0, img);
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

        RenderedPageImage? renderedImage;
        if (!cache.TryGet(pageIndex, w, h, 0, out renderedImage))
        {
            try
            {
                renderedImage = await Task.Run(() => renderer.RenderPage(doc, pageIndex, w, h, 1.0));
                cache.Add(pageIndex, w, h, 0, renderedImage);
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

        if (ScrollMode == PdfScrollMode.Continuous || ScrollMode == PdfScrollMode.TwoPageContinuous)
        {
            // 连续滚动视图通过 UpdateContinuousVisibleRange 驱动渲染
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
        else if (ScrollMode == PdfScrollMode.TwoPage)
        {
            _ = ApplyTwoPageRenderAsync(doc, renderer, cache, token, pageIndex);
        }
    }

    private async Task ApplySinglePageRenderAsync(
        IPdfDocument doc, IPdfRenderer renderer, PdfPageCache cache, int token, int pageIndex)
    {
        var page = doc.GetPage(pageIndex);
        double pw = Math.Max(page.Width, 1);
        double ph = Math.Max(page.Height, 1);
        double scale = ComputeScale(pw, ph);

        int w = Math.Max(1, (int)Math.Ceiling(pw * scale));
        int h = Math.Max(1, (int)Math.Ceiling(ph * scale));

        PageWidth = pw;
        PageHeight = ph;
        DisplayWidth = w;
        DisplayHeight = h;

        RenderedPageImage? renderedImage;
        if (!cache.TryGet(pageIndex, w, h, 0, out renderedImage))
        {
            try
            {
                renderedImage = await Task.Run(() => renderer.RenderPage(doc, pageIndex, w, h, 1.0));
                cache.Add(pageIndex, w, h, 0, renderedImage);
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
        // 保证页码为成对（例如 1-2, 3-4）
        int leftIdx = (pageIndex % 2 == 0) ? pageIndex : pageIndex - 1;
        int rightIdx = leftIdx + 1;

        var leftPage = doc.GetPage(leftIdx);
        double lpw = Math.Max(leftPage.Width, 1);
        double lph = Math.Max(leftPage.Height, 1);

        double rpw = 1, rph = 1;
        bool hasRight = rightIdx < doc.PageCount;
        if (hasRight)
        {
            var rightPage = doc.GetPage(rightIdx);
            rpw = Math.Max(rightPage.Width, 1);
            rph = Math.Max(rightPage.Height, 1);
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
        if (!cache.TryGet(leftIdx, lw, lh, 0, out leftImg))
        {
            try
            {
                leftImg = await Task.Run(() => renderer.RenderPage(doc, leftIdx, lw, lh, 1.0));
                cache.Add(leftIdx, lw, lh, 0, leftImg);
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
            if (!cache.TryGet(rightIdx, rw, rh, 0, out rightImg))
            {
                try
                {
                    rightImg = await Task.Run(() => renderer.RenderPage(doc, rightIdx, rw, rh, 1.0));
                    cache.Add(rightIdx, rw, rh, 0, rightImg);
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

            // 预加载下一组对开页
            PreloadAdjacentPages(rightIdx + 1, rightIdx + 4);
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
            pw = Pages[idx].OriginalWidth;
            ph = Pages[idx].OriginalHeight;
        }
        return ComputeScale(pw, ph);
    }

    private double ComputeScale(double pageW, double pageH)
    {
        if (pageW <= 0 || pageH <= 0) return Zoom;

        double availW = Math.Max(_availableWidth - 32, 100);
        double availH = Math.Max(_availableHeight - 32, 100);

        if (ScrollMode == PdfScrollMode.TwoPage || ScrollMode == PdfScrollMode.TwoPageContinuous)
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
