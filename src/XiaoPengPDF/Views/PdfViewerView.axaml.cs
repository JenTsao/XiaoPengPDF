using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using XiaoPengPDF.Core.Enums;
using XiaoPengPDF.ViewModels;

namespace XiaoPengPDF.Views;

public partial class PdfViewerView : UserControl
{
    private PdfViewerViewModel? _attachedVm;

    public PdfViewerView()
    {
        InitializeComponent();

        RootGrid.SizeChanged += (_, e) =>
        {
            if (DataContext is PdfViewerViewModel vm)
            {
                vm.SetAvailableSize(e.NewSize.Width, e.NewSize.Height);
            }
        };

        DataContextChanged += (_, _) => OnDataContextUpdated();
        AttachedToVisualTree += (_, _) =>
        {
            ReportInitialSize();
            AttachEvents();
        };
        DetachedFromVisualTree += (_, _) => DetachEvents();

        if (ViewerScrollViewer != null)
        {
            ViewerScrollViewer.ScrollChanged += ViewerScrollViewer_ScrollChanged;
        }
    }

    private void OnDataContextUpdated()
    {
        DetachEvents();
        AttachEvents();
        ReportInitialSize();
    }

    private void AttachEvents()
    {
        if (DataContext is PdfViewerViewModel vm)
        {
            _attachedVm = vm;
            vm.ScrollToPageRequested += Vm_ScrollToPageRequested;
        }
    }

    private void DetachEvents()
    {
        if (_attachedVm != null)
        {
            _attachedVm.ScrollToPageRequested -= Vm_ScrollToPageRequested;
            _attachedVm = null;
        }
    }

    private void Vm_ScrollToPageRequested(object? sender, int pageNumber)
    {
        if (ViewerScrollViewer == null || DataContext is not PdfViewerViewModel vm) return;

        int pageIndex = pageNumber - 1;
        const double PageSpacing = 16.0;

        if (vm.ScrollMode == PdfScrollMode.Continuous)
        {
            double targetY = 0;
            for (int i = 0; i < pageIndex && i < vm.Pages.Count; i++)
            {
                targetY += vm.Pages[i].DisplayHeight + PageSpacing;
            }
            ViewerScrollViewer.Offset = new Vector(ViewerScrollViewer.Offset.X, targetY);
        }
        else if (vm.ScrollMode == PdfScrollMode.TwoPageContinuous)
        {
            double targetY = 0;
            int spreadIndex = pageIndex / 2;
            for (int i = 0; i < spreadIndex && i < vm.Spreads.Count; i++)
            {
                targetY += vm.Spreads[i].SpreadHeight + PageSpacing;
            }
            ViewerScrollViewer.Offset = new Vector(ViewerScrollViewer.Offset.X, targetY);
        }
        else if (vm.ScrollMode == PdfScrollMode.HorizontalContinuous)
        {
            double targetX = 0;
            for (int i = 0; i < pageIndex && i < vm.Pages.Count; i++)
            {
                targetX += vm.Pages[i].DisplayWidth + PageSpacing;
            }
            ViewerScrollViewer.Offset = new Vector(targetX, ViewerScrollViewer.Offset.Y);
        }
    }

    private void ViewerScrollViewer_ScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        if (DataContext is not PdfViewerViewModel vm || !vm.IsDocumentLoaded) return;

        if (vm.ScrollMode == PdfScrollMode.Continuous)
        {
            HandleContinuousScroll(vm);
        }
        else if (vm.ScrollMode == PdfScrollMode.TwoPageContinuous)
        {
            HandleTwoPageContinuousScroll(vm);
        }
        else if (vm.ScrollMode == PdfScrollMode.HorizontalContinuous)
        {
            HandleHorizontalContinuousScroll(vm);
        }
    }

    private void HandleContinuousScroll(PdfViewerViewModel vm)
    {
        if (ViewerScrollViewer == null || vm.Pages.Count == 0) return;

        double scrollY = ViewerScrollViewer.Offset.Y;
        double viewportHeight = ViewerScrollViewer.Viewport.Height;
        if (viewportHeight <= 0) viewportHeight = 600;

        double viewportTop = scrollY;
        double viewportBottom = scrollY + viewportHeight;
        double centerFocusY = scrollY + (viewportHeight * 0.35);

        const double PageSpacing = 16.0;
        double accumulatedY = 0;
        int startIdx = -1;
        int endIdx = -1;
        int activePage = -1;

        for (int i = 0; i < vm.Pages.Count; i++)
        {
            double pageHeight = vm.Pages[i].DisplayHeight;
            double pageTop = accumulatedY;
            double pageBottom = accumulatedY + pageHeight;

            if (pageBottom >= viewportTop && pageTop <= viewportBottom)
            {
                if (startIdx == -1) startIdx = i;
                endIdx = i;
            }

            if (activePage == -1 && pageTop <= centerFocusY && centerFocusY <= pageBottom + PageSpacing)
            {
                activePage = i + 1;
            }

            accumulatedY += pageHeight + PageSpacing;
        }

        if (startIdx != -1 && endIdx != -1)
        {
            vm.UpdateContinuousVisibleRange(startIdx, endIdx);
        }

        if (activePage != -1)
        {
            vm.ReportVisiblePageFromScroll(activePage);
        }
        else if (startIdx != -1)
        {
            vm.ReportVisiblePageFromScroll(startIdx + 1);
        }
    }

    private void HandleTwoPageContinuousScroll(PdfViewerViewModel vm)
    {
        if (ViewerScrollViewer == null || vm.Spreads.Count == 0) return;

        double scrollY = ViewerScrollViewer.Offset.Y;
        double viewportHeight = ViewerScrollViewer.Viewport.Height;
        if (viewportHeight <= 0) viewportHeight = 600;

        double viewportTop = scrollY;
        double viewportBottom = scrollY + viewportHeight;
        double centerFocusY = scrollY + (viewportHeight * 0.35);

        const double PageSpacing = 16.0;
        double accumulatedY = 0;
        int startSpreadIdx = -1;
        int endSpreadIdx = -1;
        int activeSpread = -1;

        for (int i = 0; i < vm.Spreads.Count; i++)
        {
            double spreadHeight = vm.Spreads[i].SpreadHeight;
            double spreadTop = accumulatedY;
            double spreadBottom = accumulatedY + spreadHeight;

            if (spreadBottom >= viewportTop && spreadTop <= viewportBottom)
            {
                if (startSpreadIdx == -1) startSpreadIdx = i;
                endSpreadIdx = i;
            }

            if (activeSpread == -1 && spreadTop <= centerFocusY && centerFocusY <= spreadBottom + PageSpacing)
            {
                activeSpread = i;
            }

            accumulatedY += spreadHeight + PageSpacing;
        }

        if (startSpreadIdx != -1 && endSpreadIdx != -1)
        {
            int startPage = startSpreadIdx * 2;
            int endPage = Math.Min(vm.Pages.Count - 1, (endSpreadIdx * 2) + 1);
            vm.UpdateContinuousVisibleRange(startPage, endPage);
        }

        if (activeSpread != -1)
        {
            vm.ReportVisiblePageFromScroll((activeSpread * 2) + 1);
        }
        else if (startSpreadIdx != -1)
        {
            vm.ReportVisiblePageFromScroll((startSpreadIdx * 2) + 1);
        }
    }

    private void HandleHorizontalContinuousScroll(PdfViewerViewModel vm)
    {
        if (ViewerScrollViewer == null || vm.Pages.Count == 0) return;

        double scrollX = ViewerScrollViewer.Offset.X;
        double viewportWidth = ViewerScrollViewer.Viewport.Width;
        if (viewportWidth <= 0) viewportWidth = 800;

        double viewportLeft = scrollX;
        double viewportRight = scrollX + viewportWidth;
        double centerFocusX = scrollX + (viewportWidth * 0.35);

        const double PageSpacing = 16.0;
        double accumulatedX = 0;
        int startIdx = -1;
        int endIdx = -1;
        int activePage = -1;

        for (int i = 0; i < vm.Pages.Count; i++)
        {
            double pageWidth = vm.Pages[i].DisplayWidth;
            double pageLeft = accumulatedX;
            double pageRight = accumulatedX + pageWidth;

            if (pageRight >= viewportLeft && pageLeft <= viewportRight)
            {
                if (startIdx == -1) startIdx = i;
                endIdx = i;
            }

            if (activePage == -1 && pageLeft <= centerFocusX && centerFocusX <= pageRight + PageSpacing)
            {
                activePage = i + 1;
            }

            accumulatedX += pageWidth + PageSpacing;
        }

        if (startIdx != -1 && endIdx != -1)
        {
            vm.UpdateContinuousVisibleRange(startIdx, endIdx);
        }

        if (activePage != -1)
        {
            vm.ReportVisiblePageFromScroll(activePage);
        }
        else if (startIdx != -1)
        {
            vm.ReportVisiblePageFromScroll(startIdx + 1);
        }
    }

    private void ReportInitialSize()
    {
        if (DataContext is PdfViewerViewModel vm && RootGrid.Bounds.Width > 0)
        {
            vm.SetAvailableSize(RootGrid.Bounds.Width, RootGrid.Bounds.Height);
        }
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        if (DataContext is not PdfViewerViewModel vm)
        {
            base.OnPointerWheelChanged(e);
            return;
        }

        // Ctrl+滚轮缩放
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            vm.ZoomBy(e.Delta.Y > 0 ? +1 : -1);
            e.Handled = true;
            return;
        }

        // 在横向连续滚动模式下，滚轮自动转为横向滚动
        if (vm.ScrollMode == PdfScrollMode.HorizontalContinuous && ViewerScrollViewer != null)
        {
            double scrollStep = 100.0 * (e.Delta.Y > 0 ? -1 : 1);
            double newX = Math.Clamp(ViewerScrollViewer.Offset.X + scrollStep, 0, ViewerScrollViewer.Extent.Width - ViewerScrollViewer.Viewport.Width);
            ViewerScrollViewer.Offset = new Vector(newX, ViewerScrollViewer.Offset.Y);
            e.Handled = true;
            return;
        }

        base.OnPointerWheelChanged(e);
    }
}
