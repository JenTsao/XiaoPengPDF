using System.Collections.ObjectModel;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using XiaoPengPDF.Core.Enums;
using XiaoPengPDF.Core.Interfaces;
using XiaoPengPDF.Core.Models;
using XiaoPengPDF.Services;
using XiaoPengPDF.Utils;
using XiaoPengPDF.Infrastructure.Logging;

namespace XiaoPengPDF.ViewModels;

public partial class PrintDialogViewModel : ViewModelBase
{
    private readonly IPdfDocument _document;
    private readonly IPdfRenderer _renderer;
    private readonly string _filePath;
    private readonly IPrintService _printService;
    private CancellationTokenSource? _cts;

    [ObservableProperty]
    private string _fileName = "";

    [ObservableProperty]
    private int _totalPages;

    [ObservableProperty]
    private int _currentPageNumber;

    [ObservableProperty]
    private ObservableCollection<PrinterInfo> _printers = new();

    [ObservableProperty]
    private PrinterInfo? _selectedPrinter;

    [ObservableProperty]
    private int _copies = 1;

    [ObservableProperty]
    private PrintRangeMode _rangeMode = PrintRangeMode.AllPages;

    [ObservableProperty]
    private string _customPageRange = "";

    [ObservableProperty]
    private PrintOrientation _orientation = PrintOrientation.Auto;

    [ObservableProperty]
    private int _selectedDpi = 300;

    [ObservableProperty]
    private string _summaryText = "";

    [ObservableProperty]
    private bool _isPrinting = false;

    [ObservableProperty]
    private double _progressPercentage = 0.0;

    [ObservableProperty]
    private string _statusMessage = "就绪";

    [ObservableProperty]
    private Bitmap? _previewImage;

    [ObservableProperty]
    private int _previewPageNumber = 1;

    public bool IsAllPagesChecked
    {
        get => RangeMode == PrintRangeMode.AllPages;
        set { if (value) { RangeMode = PrintRangeMode.AllPages; UpdateSummary(); } }
    }

    public bool IsCurrentPageChecked
    {
        get => RangeMode == PrintRangeMode.CurrentPage;
        set { if (value) { RangeMode = PrintRangeMode.CurrentPage; UpdateSummary(); } }
    }

    public bool IsCustomRangeChecked
    {
        get => RangeMode == PrintRangeMode.CustomRange;
        set { if (value) { RangeMode = PrintRangeMode.CustomRange; UpdateSummary(); } }
    }

    public bool IsOrientationAutoChecked
    {
        get => Orientation == PrintOrientation.Auto;
        set { if (value) Orientation = PrintOrientation.Auto; }
    }

    public bool IsOrientationPortraitChecked
    {
        get => Orientation == PrintOrientation.Portrait;
        set { if (value) Orientation = PrintOrientation.Portrait; }
    }

    public bool IsOrientationLandscapeChecked
    {
        get => Orientation == PrintOrientation.Landscape;
        set { if (value) Orientation = PrintOrientation.Landscape; }
    }

    public Action? RequestClose { get; set; }

    public PrintDialogViewModel(
        IPdfDocument document,
        IPdfRenderer renderer,
        string filePath,
        int activePage,
        IPrintService? printService = null)
    {
        _document = document;
        _renderer = renderer;
        _filePath = filePath;
        _printService = printService ?? new PrintService();

        FileName = Path.GetFileName(filePath);
        TotalPages = document.PageCount;
        CurrentPageNumber = Math.Clamp(activePage, 1, TotalPages);
        PreviewPageNumber = CurrentPageNumber;
        CustomPageRange = $"1-{TotalPages}";

        LoadPrinters();
        UpdateSummary();
        _ = LoadPreviewPageAsync(PreviewPageNumber);
    }

    private void LoadPrinters()
    {
        var list = _printService.GetInstalledPrinters();
        Printers.Clear();
        foreach (var p in list)
        {
            Printers.Add(p);
        }

        SelectedPrinter = _printService.GetDefaultPrinter() ?? Printers.FirstOrDefault();
    }

    [RelayCommand]
    private void IncreaseCopies()
    {
        if (Copies < 99)
        {
            Copies++;
            UpdateSummary();
        }
    }

    [RelayCommand]
    private void DecreaseCopies()
    {
        if (Copies > 1)
        {
            Copies--;
            UpdateSummary();
        }
    }

    [RelayCommand]
    private void NextPreviewPage()
    {
        if (PreviewPageNumber < TotalPages)
        {
            PreviewPageNumber++;
            _ = LoadPreviewPageAsync(PreviewPageNumber);
        }
    }

    [RelayCommand]
    private void PreviousPreviewPage()
    {
        if (PreviewPageNumber > 1)
        {
            PreviewPageNumber--;
            _ = LoadPreviewPageAsync(PreviewPageNumber);
        }
    }

    private async Task LoadPreviewPageAsync(int pageNumber)
    {
        int pageIndex = pageNumber - 1;
        try
        {
            var page = _document.GetPage(pageIndex);
            const int PreviewW = 320;
            const int PreviewH = 440;
            double fit = Math.Min((double)PreviewW / page.Width, (double)PreviewH / page.Height);
            int w = Math.Max(1, (int)Math.Ceiling(page.Width * fit));
            int h = Math.Max(1, (int)Math.Ceiling(page.Height * fit));

            var rendered = await Task.Run(() => _renderer.RenderPage(_document, pageIndex, w, h, 1.0));
            var bmp = BitmapFactory.FromRgbaBytes(rendered.Pixels, rendered.Width, rendered.Height);

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                var old = PreviewImage;
                PreviewImage = bmp;
                old?.Dispose();
            });
        }
        catch (Exception ex)
        {
            LoggingService.Error($"Failed to load print preview for page {pageNumber}", ex);
        }
    }

    partial void OnCustomPageRangeChanged(string value)
    {
        UpdateSummary();
    }

    private void UpdateSummary()
    {
        int pagesCount = RangeMode switch
        {
            PrintRangeMode.CurrentPage => 1,
            PrintRangeMode.CustomRange => _printService.ParsePageRange(CustomPageRange, TotalPages).Count,
            _ => TotalPages
        };

        int totalSheets = pagesCount * Copies;
        SummaryText = $"将打印 {pagesCount} 页 × {Copies} 份（共 {totalSheets} 页）";
    }

    [RelayCommand]
    private async Task StartPrintAsync()
    {
        if (SelectedPrinter == null)
        {
            StatusMessage = "请先选择目标打印机";
            return;
        }

        IsPrinting = true;
        ProgressPercentage = 0.0;
        StatusMessage = "正在初始化打印作业...";
        _cts = new CancellationTokenSource();

        var options = new PrintJobOptions
        {
            PrinterName = SelectedPrinter.Name,
            Copies = Copies,
            RangeMode = RangeMode,
            CustomPageRange = RangeMode == PrintRangeMode.CurrentPage ? CurrentPageNumber.ToString() : CustomPageRange,
            Orientation = Orientation,
            Dpi = SelectedDpi
        };

        var progress = new Progress<double>(p =>
        {
            ProgressPercentage = Math.Clamp(p * 100, 0, 100);
            StatusMessage = $"正在处理与发送打印数据... {(int)ProgressPercentage}%";
        });

        try
        {
            bool result = await _printService.PrintAsync(
                _document,
                _renderer,
                _filePath,
                options,
                progress,
                _cts.Token);

            if (result)
            {
                StatusMessage = "打印作业已成功提交到打印机！";
                await Task.Delay(1000);
                RequestClose?.Invoke();
            }
            else
            {
                StatusMessage = "打印作业提交失败，请检查打印机状态。";
            }
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "打印已被取消。";
        }
        catch (Exception ex)
        {
            LoggingService.Error("Print execution error", ex);
            StatusMessage = $"打印出错: {ex.Message}";
        }
        finally
        {
            IsPrinting = false;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        if (IsPrinting)
        {
            _cts?.Cancel();
            StatusMessage = "正在取消打印...";
        }
        else
        {
            RequestClose?.Invoke();
        }
    }
}
