using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;

namespace XiaoPengPDF.ViewModels;

/// <summary>
/// 连续滚动/排版视图中的单页 ViewModel
/// </summary>
public partial class PdfPageItemViewModel : ViewModelBase
{
    [ObservableProperty]
    private int _pageNumber;

    [ObservableProperty]
    private int _pageIndex;

    [ObservableProperty]
    private double _originalWidth;

    [ObservableProperty]
    private double _originalHeight;

    [ObservableProperty]
    private double _displayWidth;

    [ObservableProperty]
    private double _displayHeight;

    [ObservableProperty]
    private Bitmap? _pageImageSource;

    [ObservableProperty]
    private bool _isLoaded;

    public void DisposeImage()
    {
        var old = PageImageSource;
        PageImageSource = null;
        IsLoaded = false;
        old?.Dispose();
    }
}

/// <summary>
/// 双页连续滚动排版中的跨页行 ViewModel
/// </summary>
public partial class PdfSpreadItemViewModel : ViewModelBase
{
    [ObservableProperty]
    private int _spreadIndex;

    [ObservableProperty]
    private PdfPageItemViewModel _leftPage = null!;

    [ObservableProperty]
    private PdfPageItemViewModel? _rightPage;

    [ObservableProperty]
    private double _spreadWidth;

    [ObservableProperty]
    private double _spreadHeight;

    public void UpdateDimensions()
    {
        SpreadWidth = LeftPage.DisplayWidth + (RightPage != null ? RightPage.DisplayWidth + 16 : 0);
        SpreadHeight = Math.Max(LeftPage.DisplayHeight, RightPage?.DisplayHeight ?? 0);
    }
}
