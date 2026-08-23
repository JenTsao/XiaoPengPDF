using Avalonia.Controls;
using Avalonia.Input;
using XiaoPengPDF.ViewModels;

namespace XiaoPengPDF.Views;

public partial class PdfThumbnailListView : UserControl
{
    public PdfThumbnailListView()
    {
        InitializeComponent();
    }

    private void Thumbnail_OnTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Border { DataContext: PdfThumbnailViewModel item } &&
            DataContext is PdfThumbnailListViewModel vm)
        {
            vm.SelectThumbnail(item);
        }
    }
}
