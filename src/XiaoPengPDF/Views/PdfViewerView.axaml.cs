using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using XiaoPengPDF.ViewModels;

namespace XiaoPengPDF.Views;

public partial class PdfViewerView : UserControl
{
    public PdfViewerView()
    {
        InitializeComponent();

        // 把可视区域尺寸同步给 VM，FitWidth/FitPage 才能随窗口变化（原实现从未接线）
        RootGrid.SizeChanged += (_, e) =>
        {
            if (DataContext is PdfViewerViewModel vm)
            {
                vm.SetAvailableSize(e.NewSize.Width, e.NewSize.Height);
            }
        };

        DataContextChanged += (_, _) => ReportInitialSize();
        AttachedToVisualTree += (_, _) => ReportInitialSize();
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
        // Ctrl+滚轮缩放
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && DataContext is PdfViewerViewModel vm)
        {
            vm.ZoomBy(e.Delta.Y > 0 ? +1 : -1);
            e.Handled = true;
            return;
        }

        base.OnPointerWheelChanged(e);
    }
}
