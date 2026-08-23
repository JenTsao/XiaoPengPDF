using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using XiaoPengPDF.Core.Enums;
using XiaoPengPDF.Core.Interfaces;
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

    [ObservableProperty]
    private double _zoom = 1.0;

    [ObservableProperty]
    private int _currentPage = 1;

    [ObservableProperty]
    private Bitmap? _currentPageImageSource;

    [ObservableProperty]
    private double _pageWidth;

    [ObservableProperty]
    private double _pageHeight;

    /// <summary>实际显示尺寸（像素），随缩放/适应模式变化。原实现绑定未缩放的 PageWidth/PageHeight，导致缩放无效。</summary>
    [ObservableProperty]
    private double _displayWidth;

    [ObservableProperty]
    private double _displayHeight;

    [ObservableProperty]
    private bool _isDocumentLoaded = false;

    public event EventHandler? RenderCompleted;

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
            // 窗口拖动会高频触发 SizeChanged，防抖后重渲染
            RestartResizeDebounce();
        }
    }

    public void LoadDocument(PdfDocumentService documentService)
    {
        if (documentService.CurrentDocument == null) return;
        if (documentService.CurrentDocument.PageCount == 0) return;

        IsDocumentLoaded = true;
        _fitMode = PdfFitMode.FitWidth;
        Zoom = 1.0;
        CurrentPage = 1;
        RequestRender();
    }

    public void Reset()
    {
        _renderToken++; // 作废在途渲染
        IsDocumentLoaded = false;
        CurrentPageImageSource?.Dispose();
        CurrentPageImageSource = null;
        CurrentPage = 1;
        DisplayWidth = 0;
        DisplayHeight = 0;
        PageWidth = 0;
        PageHeight = 0;
    }

    public void SetZoom(double zoom)
    {
        Zoom = Math.Clamp(zoom, 0.1, 5.0);
        _fitMode = PdfFitMode.Custom;
        RequestRender();
    }

    /// <summary>Ctrl+滚轮等增量缩放入口。</summary>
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
        RequestRender();
    }

    public void GoToPage(int pageNumber)
    {
        if (_documentService.CurrentDocument == null) return;
        if (!IsDocumentLoaded) return;

        int clamped = Math.Clamp(pageNumber, 1, _documentService.CurrentDocument.PageCount);
        if (clamped == CurrentPage && CurrentPageImageSource != null)
            return;

        CurrentPage = clamped;
        RequestRender();
    }

    /// <summary>一次后台渲染的结果。</summary>
    private sealed record RenderResult(int Token, int Width, int Height, double PageW, double PageH, byte[]? Pixels);

    private void RequestRender()
    {
        var doc = _documentService.CurrentDocument;
        if (doc == null || doc.PageCount == 0)
            return;

        int token = ++_renderToken;
        int pageIndex = CurrentPage - 1;
        double zoom = Zoom;
        var mode = _fitMode;
        double availW = _availableWidth;
        double availH = _availableHeight;
        var renderer = _documentService.Renderer;

        // 后台渲染完成后回到 UI 线程更新属性（await 默认捕获当前同步上下文）
        _ = ApplyRenderResultAsync(doc, renderer, token, pageIndex, zoom, mode, availW, availH);
    }

    private async Task ApplyRenderResultAsync(
        IPdfDocument doc, IPdfRenderer renderer,
        int token, int pageIndex,
        double zoom, PdfFitMode mode,
        double availW, double availH)
    {
        var r = await RenderCoreAsync(doc, renderer, token, pageIndex, zoom, mode, availW, availH);

        if (r.Pixels is null || r.Token != Volatile.Read(ref _renderToken))
            return; // 渲染失败或已有更新的请求

        PageWidth = r.PageW;
        PageHeight = r.PageH;
        DisplayWidth = r.Width;
        DisplayHeight = r.Height;

        try
        {
            var newBitmap = BitmapFactory.FromRgbaBytes(r.Pixels, r.Width, r.Height);
            var old = CurrentPageImageSource;
            CurrentPageImageSource = newBitmap;
            old?.Dispose();
            RenderCompleted?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            LoggingService.Error("Failed to create page bitmap", ex);
        }
    }

    private static async Task<RenderResult> RenderCoreAsync(
        IPdfDocument doc, IPdfRenderer renderer,
        int token, int pageIndex,
        double zoom, PdfFitMode mode,
        double availW, double availH)
    {
        try
        {
            var page = doc.GetPage(pageIndex);
            double pw = Math.Max(page.Width, 1);
            double ph = Math.Max(page.Height, 1);
            double scale = ComputeScale(mode, zoom, pw, ph, availW, availH);

            int w = Math.Max(1, (int)Math.Ceiling(pw * scale));
            int h = Math.Max(1, (int)Math.Ceiling(ph * scale));

            var image = await Task.Run(() => renderer.RenderPage(doc, pageIndex, w, h, 1.0));
            return new RenderResult(token, image.Width, image.Height, pw, ph, image.Pixels);
        }
        catch (Exception ex)
        {
            LoggingService.Error($"Failed to render page {pageIndex + 1}", ex);
            return new RenderResult(token, 0, 0, 0, 0, null);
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
        // 尺寸变化只影响适应类模式的渲染比例；具体比例在后台渲染时按实际页面尺寸计算
        if (_fitMode != PdfFitMode.Custom)
        {
            RequestRender();
        }
    }

    private double ComputeScale()
    {
        return ComputeScale(_fitMode, Zoom, Math.Max(PageWidth, 1), Math.Max(PageHeight, 1), _availableWidth, _availableHeight);
    }

    private static double ComputeScale(PdfFitMode mode, double zoom, double pageW, double pageH, double availW, double availH)
    {
        if (pageW <= 0 || pageH <= 0)
            return zoom;

        return mode switch
        {
            PdfFitMode.FitWidth => Math.Max(availW / pageW, 0.05),
            PdfFitMode.FitHeight => Math.Max(availH / pageH, 0.05),
            PdfFitMode.FitPage => Math.Max(Math.Min(availW / pageW, availH / pageH), 0.05),
            _ => Math.Clamp(zoom, 0.1, 5.0)
        };
    }
}
