using Avalonia.Controls;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using XiaoPengPDF.Services;
using XiaoPengPDF.Infrastructure.Logging;
using XiaoPengPDF.Core.Models;
using XiaoPengPDF.Core.Enums;

namespace XiaoPengPDF.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    private readonly PdfDocumentService _documentService;
    private readonly SettingsService _settingsService;
    private readonly RecentFilesService _recentFilesService;
    private readonly BookmarkService _bookmarkService;
    private Window? _window;
    private List<PdfSearchResult> _searchResults = new();
    private int _currentSearchIndex = -1;
    private bool _isSearching;

    [ObservableProperty]
    private string _title = "小鹏PDF阅读器";

    [ObservableProperty]
    private string _statusText = "就绪";

    [ObservableProperty]
    private string _searchResultInfo = "";

    [ObservableProperty]
    private string _zoomInfo = "适应宽度";

    [ObservableProperty]
    private string _zoomPercent = "";

    [ObservableProperty]
    private bool _isSidebarVisible = true;

    [ObservableProperty]
    private bool _isSearchPanelVisible = false;

    [ObservableProperty]
    private string _searchText = "";

    [ObservableProperty]
    private object? _currentSidebarContent;

    [ObservableProperty]
    private object? _pdfViewerContent;

    [ObservableProperty]
    private PdfViewerViewModel? _pdfViewerViewModel;

    [ObservableProperty]
    private PdfThumbnailListViewModel? _thumbnailListViewModel;

    [ObservableProperty]
    private PdfOutlineViewModel? _outlineViewModel;

    [ObservableProperty]
    private BookmarkPanelViewModel? _bookmarkPanelViewModel;

    [ObservableProperty]
    private double _currentZoom = 1.0;

    [ObservableProperty]
    private int _currentPage = 1;

    [ObservableProperty]
    private int _totalPages = 0;

    [ObservableProperty]
    private string _currentPageInput = "1";

    [ObservableProperty]
    private bool _isDarkMode = false;

    [ObservableProperty]
    private PdfDocument? _currentDocument;

    [ObservableProperty]
    private PdfScrollMode _currentScrollMode = PdfScrollMode.SinglePage;

    [ObservableProperty]
    private string _scrollModeDisplayName = "单页视图";

    [ObservableProperty]
    private PdfPageColorMode _currentColorMode = PdfPageColorMode.Default;

    public bool IsSinglePageActive => CurrentScrollMode == PdfScrollMode.SinglePage;
    public bool IsContinuousActive => CurrentScrollMode == PdfScrollMode.Continuous;
    public bool IsTwoPageActive => CurrentScrollMode == PdfScrollMode.TwoPage;
    public bool IsTwoPageContinuousActive => CurrentScrollMode == PdfScrollMode.TwoPageContinuous;
    public bool IsBookActive => CurrentScrollMode == PdfScrollMode.Book;
    public bool IsHorizontalContinuousActive => CurrentScrollMode == PdfScrollMode.HorizontalContinuous;

    public MainWindowViewModel()
    {
        _settingsService = new SettingsService();
        _documentService = new PdfDocumentService();
        _recentFilesService = new RecentFilesService(_settingsService.Settings);
        _bookmarkService = new BookmarkService();

        IsDarkMode = App.IsDarkMode;

        if (Enum.TryParse<PdfScrollMode>(_settingsService.Settings.DefaultScrollMode, out var savedMode))
        {
            _currentScrollMode = savedMode;
            _scrollModeDisplayName = GetScrollModeDisplayName(savedMode);
        }

        PdfViewerViewModel = new PdfViewerViewModel(_documentService);
        PdfViewerViewModel.SetScrollMode(CurrentScrollMode);

        PdfViewerViewModel.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(PdfViewerViewModel.CurrentPage))
            {
                if (CurrentPage != PdfViewerViewModel.CurrentPage)
                {
                    CurrentPage = PdfViewerViewModel.CurrentPage;
                    SyncPageInput(CurrentPage);
                }
            }
            else if (e.PropertyName == nameof(PdfViewerViewModel.Zoom) || e.PropertyName == nameof(PdfViewerViewModel.ScrollMode))
            {
                CurrentZoom = PdfViewerViewModel.Zoom;
                ZoomPercent = $"{(int)Math.Round(CurrentZoom * 100)}%";
                UpdateZoomInfo();
            }
        };

        ThumbnailListViewModel = new PdfThumbnailListViewModel(_documentService, GoToPage);
        OutlineViewModel = new PdfOutlineViewModel(_documentService, GoToPage);
        BookmarkPanelViewModel = new BookmarkPanelViewModel(
            _bookmarkService,
            () => _documentService.CurrentDocument?.FilePath ?? "",
            () => CurrentPage,
            GoToPage);

        PdfViewerContent = PdfViewerViewModel;
        CurrentSidebarContent = ThumbnailListViewModel;
    }

    /// <summary>
    /// 页码输入框回车提交（原实现绑定 OnCurrentPageInputChanged，每敲一个数字就跳一次页）。
    /// </summary>
    [RelayCommand]
    private void CommitPageInput()
    {
        if (TotalPages <= 0)
            return;

        if (int.TryParse(CurrentPageInput?.Trim(), out int page) && page >= 1 && page <= TotalPages)
        {
            GoToPage(page);
        }
        else
        {
            // 非法输入恢复为当前页
            SyncPageInput(CurrentPage);
            StatusText = $"请输入 1 到 {TotalPages} 之间的页码";
        }
    }

    public void SetWindow(Window window)
    {
        _window = window;
    }

    [RelayCommand]
    private async Task OpenAsync()
    {
        if (_window == null) return;

        var files = await _window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "打开PDF文件",
            AllowMultiple = false,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("PDF文件") { Patterns = new[] { "*.pdf" } }
            }
        });

        if (files.Count > 0)
        {
            OpenFile(files[0].Path.LocalPath);
        }
    }

    public async void OpenFile(string filePath, string? password = null)
    {
        try
        {
            LoggingService.Info($"Opening file: {filePath}");

            try
            {
                _documentService.LoadDocument(filePath, password);
            }
            catch (XiaoPengPDF.Core.Exceptions.PdfPasswordException)
            {
                var pwdVm = new PasswordDialogViewModel(filePath);
                var dialog = new Views.PasswordDialog { DataContext = pwdVm };
                if (_window != null)
                {
                    await dialog.ShowDialog(_window);
                }
                else
                {
                    dialog.Show();
                }

                if (pwdVm.IsConfirmed && !string.IsNullOrEmpty(pwdVm.Password))
                {
                    OpenFile(filePath, pwdVm.Password);
                }
                else
                {
                    StatusText = "已取消打开加密文档";
                }
                return;
            }

            var loadedDoc = _documentService.CurrentDocument!;

            CurrentDocument = new PdfDocument
            {
                FilePath = filePath,
                FileName = System.IO.Path.GetFileName(filePath),
                PageCount = loadedDoc.PageCount,
                FileSize = SafeFileSize(filePath),
                LastOpened = DateTime.Now
            };

            TotalPages = CurrentDocument.PageCount;
            CurrentPage = 1;
            SyncPageInput(1);
            Title = $"小鹏PDF阅读器 - {CurrentDocument.FileName}";

            PdfViewerViewModel?.LoadDocument(_documentService);
            ThumbnailListViewModel?.LoadDocument(_documentService);
            OutlineViewModel?.LoadDocument(_documentService);
            _ = BookmarkPanelViewModel?.LoadBookmarksAsync(filePath);

            // 与查看器的 FitWidth 初始状态保持一致
            CurrentZoom = PdfViewerViewModel?.Zoom ?? 1.0;
            ZoomInfo = "适应宽度";
            ZoomPercent = $"{(int)(CurrentZoom * 100)}%";

            _searchResults.Clear();
            _currentSearchIndex = -1;
            SearchResultInfo = "";

            _recentFilesService.AddRecentFile(filePath);
            StatusText = $"已加载: {System.IO.Path.GetFileName(filePath)} ({TotalPages} 页)";
        }
        catch (Exception ex)
        {
            LoggingService.Error($"Failed to open file: {filePath}", ex);
            StatusText = $"打开失败: {ex.Message}";
        }
    }

    private static long SafeFileSize(string filePath)
    {
        try
        {
            return new FileInfo(filePath).Length;
        }
        catch
        {
            return 0;
        }
    }

    [RelayCommand]
    private void NextPage()
    {
        if (TotalPages <= 0) return;
        int step = (CurrentScrollMode == PdfScrollMode.TwoPage || CurrentScrollMode == PdfScrollMode.TwoPageContinuous) ? 2 : 1;
        if (CurrentPage < TotalPages)
        {
            GoToPage(Math.Min(TotalPages, CurrentPage + step));
        }
    }

    [RelayCommand]
    private void PreviousPage()
    {
        if (TotalPages <= 0) return;
        int step = (CurrentScrollMode == PdfScrollMode.TwoPage || CurrentScrollMode == PdfScrollMode.TwoPageContinuous) ? 2 : 1;
        if (CurrentPage > 1)
        {
            GoToPage(Math.Max(1, CurrentPage - step));
        }
    }

    private void GoToPage(int pageNumber)
    {
        if (pageNumber >= 1 && pageNumber <= TotalPages)
        {
            CurrentPage = pageNumber;
            SyncPageInput(pageNumber);
            PdfViewerViewModel?.GoToPage(CurrentPage);
        }
    }

    private void SyncPageInput(int page)
    {
        string text = page.ToString();
        if (CurrentPageInput != text)
        {
            CurrentPageInput = text;
        }
    }

    [RelayCommand]
    private void GoToFirstPage()
    {
        if (TotalPages > 0) GoToPage(1);
    }

    [RelayCommand]
    private void GoToLastPage()
    {
        if (TotalPages > 0) GoToPage(TotalPages);
    }

    [RelayCommand]
    private void ShowGoToPage()
    {
        IsSearchPanelVisible = false;
        SyncPageInput(CurrentPage);
    }

    [RelayCommand]
    private void Close()
    {
        _documentService.CloseDocument();
        CurrentDocument = null;
        TotalPages = 0;
        CurrentPage = 1;
        SyncPageInput(1);
        Title = "小鹏PDF阅读器";
        StatusText = "就绪";
        _searchResults.Clear();
        _currentSearchIndex = -1;

        // 清理各面板，避免显示上一个文档的残留内容
        PdfViewerViewModel?.Reset();
        ThumbnailListViewModel?.Reset();
        OutlineViewModel?.Reset();
        BookmarkPanelViewModel?.Reset();

        ZoomInfo = "适应宽度";
        ZoomPercent = "";
    }

    [RelayCommand]
    private void Exit()
    {
        _window?.Close();
    }

    [RelayCommand]
    private void ZoomIn() => ApplyZoomStep(+1);

    [RelayCommand]
    private void ZoomOut() => ApplyZoomStep(-1);

    private void ApplyZoomStep(int steps)
    {
        if (TotalPages <= 0) return;

        // 以 10% 整数步进，避免二进制浮点累加漂移（0.1+0.2 != 0.3）
        int percent = Math.Clamp((int)Math.Round(CurrentZoom * 100 / 10.0) * 10 + steps * 10, 10, 500);

        CurrentZoom = percent / 100.0;
        ZoomPercent = $"{percent}%";
        PdfViewerViewModel?.SetZoom(CurrentZoom);
        UpdateZoomInfo();
    }

    public void ZoomByWheel(int steps) => ApplyZoomStep(steps);

    [RelayCommand]
    private void FitWidth()
    {
        PdfViewerViewModel?.SetFitMode(PdfFitMode.FitWidth);
        CurrentZoom = PdfViewerViewModel?.Zoom ?? CurrentZoom;
        ZoomPercent = $"{(int)Math.Round(CurrentZoom * 100)}%";
        ZoomInfo = "适应宽度";
        UpdateZoomInfo();
    }

    [RelayCommand]
    private void FitPage()
    {
        PdfViewerViewModel?.SetFitMode(PdfFitMode.FitPage);
        CurrentZoom = PdfViewerViewModel?.Zoom ?? CurrentZoom;
        ZoomPercent = $"{(int)Math.Round(CurrentZoom * 100)}%";
        ZoomInfo = "适应页面";
        UpdateZoomInfo();
    }

    [RelayCommand]
    private void SetSinglePageMode() => SetScrollMode(PdfScrollMode.SinglePage);

    [RelayCommand]
    private void SetContinuousMode() => SetScrollMode(PdfScrollMode.Continuous);

    [RelayCommand]
    private void SetTwoPageMode() => SetScrollMode(PdfScrollMode.TwoPage);

    [RelayCommand]
    private void SetTwoPageContinuousMode() => SetScrollMode(PdfScrollMode.TwoPageContinuous);

    [RelayCommand]
    private void SetBookMode() => SetScrollMode(PdfScrollMode.Book);

    [RelayCommand]
    private void SetHorizontalContinuousMode() => SetScrollMode(PdfScrollMode.HorizontalContinuous);

    [RelayCommand]
    private void RotateClockwise() => PdfViewerViewModel?.RotateClockwise();

    [RelayCommand]
    private void RotateCounterClockwise() => PdfViewerViewModel?.RotateCounterClockwise();

    [RelayCommand]
    private void SetColorDefault() => SetColorMode(PdfPageColorMode.Default);

    [RelayCommand]
    private void SetColorSepia() => SetColorMode(PdfPageColorMode.Sepia);

    [RelayCommand]
    private void SetColorGreen() => SetColorMode(PdfPageColorMode.Green);

    [RelayCommand]
    private void SetColorNight() => SetColorMode(PdfPageColorMode.Night);

    public void SetColorMode(PdfPageColorMode mode)
    {
        CurrentColorMode = mode;
        PdfViewerViewModel?.SetColorMode(mode);
    }

    public void SetScrollMode(PdfScrollMode mode)
    {
        CurrentScrollMode = mode;
        ScrollModeDisplayName = GetScrollModeDisplayName(mode);
        PdfViewerViewModel?.SetScrollMode(mode);
        CurrentZoom = PdfViewerViewModel?.Zoom ?? CurrentZoom;
        ZoomPercent = $"{(int)Math.Round(CurrentZoom * 100)}%";
        UpdateZoomInfo();

        _settingsService.Settings.DefaultScrollMode = mode.ToString();
        _settingsService.Save();
    }

    partial void OnCurrentScrollModeChanged(PdfScrollMode value)
    {
        OnPropertyChanged(nameof(IsSinglePageActive));
        OnPropertyChanged(nameof(IsContinuousActive));
        OnPropertyChanged(nameof(IsTwoPageActive));
        OnPropertyChanged(nameof(IsTwoPageContinuousActive));
        OnPropertyChanged(nameof(IsBookActive));
        OnPropertyChanged(nameof(IsHorizontalContinuousActive));
    }

    private void UpdateZoomInfo()
    {
        int percent = (int)Math.Round(CurrentZoom * 100);
        ZoomInfo = $"{ScrollModeDisplayName} · {percent}%";
    }

    private static string GetScrollModeDisplayName(PdfScrollMode mode) => mode switch
    {
        PdfScrollMode.Continuous => "纵向连续",
        PdfScrollMode.TwoPage => "双页并排",
        PdfScrollMode.TwoPageContinuous => "双页连续",
        PdfScrollMode.Book => "书籍模式",
        PdfScrollMode.HorizontalContinuous => "横向连续",
        _ => "单页视图"
    };

    [RelayCommand]
    private void FullScreen()
    {
        if (_window != null)
        {
            _window.WindowState = _window.WindowState == WindowState.FullScreen
                ? WindowState.Normal
                : WindowState.FullScreen;
        }
    }

    [RelayCommand]
    private void ToggleSearch()
    {
        IsSearchPanelVisible = !IsSearchPanelVisible;
        if (!IsSearchPanelVisible)
        {
            ClearSearchState();
        }
    }

    [RelayCommand]
    private void CloseSearch()
    {
        IsSearchPanelVisible = false;
        ClearSearchState();
    }

    private void ClearSearchState()
    {
        SearchText = "";
        _searchResults.Clear();
        _currentSearchIndex = -1;
        SearchResultInfo = "";
    }

    /// <summary>异步执行全文搜索，避免大文档阻塞 UI 线程。</summary>
    [RelayCommand]
    private async Task SearchAsync()
    {
        if (string.IsNullOrWhiteSpace(SearchText) || _documentService.CurrentDocument == null)
        {
            SearchResultInfo = "请输入搜索内容";
            return;
        }

        if (_isSearching)
            return; // 防止并发搜索

        _isSearching = true;
        try
        {
            StatusText = $"正在搜索: {SearchText}";
            var query = SearchText;
            var document = _documentService.CurrentDocument;

            var results = await Task.Run(() => _documentService.SearchService.Search(document, query));

            // 搜索期间可能已切换文档
            if (!ReferenceEquals(_documentService.CurrentDocument, document))
                return;

            _searchResults = results;
            _currentSearchIndex = results.Count > 0 ? 0 : -1;

            if (results.Count > 0)
            {
                NavigateToSearchResult();
            }
            else
            {
                SearchResultInfo = "未找到匹配项";
                StatusText = "搜索完成";
            }
        }
        catch (Exception ex)
        {
            LoggingService.Error($"Search failed: {SearchText}", ex);
            SearchResultInfo = "搜索失败";
            StatusText = $"搜索失败: {ex.Message}";
        }
        finally
        {
            _isSearching = false;
        }
    }

    [RelayCommand]
    private void SearchPrevious()
    {
        if (_searchResults.Count == 0) return;

        _currentSearchIndex--;
        if (_currentSearchIndex < 0)
            _currentSearchIndex = _searchResults.Count - 1;

        NavigateToSearchResult();
    }

    [RelayCommand]
    private void SearchNext()
    {
        if (_searchResults.Count == 0) return;

        _currentSearchIndex++;
        if (_currentSearchIndex >= _searchResults.Count)
            _currentSearchIndex = 0;

        NavigateToSearchResult();
    }

    private void NavigateToSearchResult()
    {
        if (_currentSearchIndex < 0 || _currentSearchIndex >= _searchResults.Count) return;

        var result = _searchResults[_currentSearchIndex];
        GoToPage(result.PageNumber + 1);
        SearchResultInfo = $"找到 {_searchResults.Count} 个结果 ({_currentSearchIndex + 1}/{_searchResults.Count})";
        StatusText = $"第 {result.PageNumber + 1} 页，共 {_searchResults.Count} 个结果";
    }

    [RelayCommand]
    private void ShowThumbnails()
    {
        CurrentSidebarContent = ThumbnailListViewModel;
        IsSidebarVisible = true;
    }

    [RelayCommand]
    private void ShowOutline()
    {
        CurrentSidebarContent = OutlineViewModel;
        IsSidebarVisible = true;
    }

    [RelayCommand]
    private void ShowBookmarks()
    {
        CurrentSidebarContent = BookmarkPanelViewModel;
        IsSidebarVisible = true;
    }

    [RelayCommand]
    private void ToggleSidebar()
    {
        IsSidebarVisible = !IsSidebarVisible;
    }

    [RelayCommand]
    private void About()
    {
        StatusText = "小鹏PDF阅读器 v1.0.0";
    }

    [RelayCommand]
    private void ToggleTheme()
    {
        App.ToggleTheme();

        // 通过统一的设置实例持久化，避免与最近文件保存互相覆盖
        _settingsService.Settings.Theme = App.IsDarkMode ? "Dark" : "Light";
        _settingsService.Save();

        IsDarkMode = App.IsDarkMode;
        StatusText = App.IsDarkMode ? "已切换到暗色模式" : "已切换到浅色模式";
    }

    [RelayCommand]
    private async Task PrintAsync()
    {
        if (_documentService.CurrentDocument == null || string.IsNullOrEmpty(_currentDocument?.FilePath))
        {
            StatusText = "请先打开PDF文件";
            return;
        }

        try
        {
            StatusText = "正在打开打印设置...";
            var printVm = new PrintDialogViewModel(
                _documentService.CurrentDocument,
                _documentService.Renderer,
                _currentDocument.FilePath,
                CurrentPage);

            var printDialog = new Views.PrintDialog
            {
                DataContext = printVm
            };

            if (_window != null)
            {
                await printDialog.ShowDialog(_window);
            }
            else
            {
                printDialog.Show();
            }

            StatusText = "就绪";
        }
        catch (Exception ex)
        {
            LoggingService.Error("Print dialog failed", ex);
            StatusText = $"打开打印失败: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task CopyCurrentPageText()
    {
        if (_documentService.CurrentDocument == null)
        {
            StatusText = "请先打开PDF文件";
            return;
        }

        try
        {
            var doc = _documentService.CurrentDocument;
            int pageIndex = CurrentPage - 1;

            string text = await Task.Run(() => _documentService.TextExtractor.ExtractText(doc, pageIndex));

            if (!string.IsNullOrEmpty(text))
            {
                var topLevel = TopLevel.GetTopLevel(_window);
                if (topLevel != null && topLevel.Clipboard != null)
                {
                    await topLevel.Clipboard.SetTextAsync(text);
                    StatusText = $"已复制第 {CurrentPage} 页文本到剪贴板";
                }
                else
                {
                    StatusText = "无法访问剪贴板";
                }
            }
            else
            {
                StatusText = "当前页没有可复制的文本";
            }
        }
        catch (Exception ex)
        {
            LoggingService.Error("Copy text failed", ex);
            StatusText = $"复制失败: {ex.Message}";
        }
    }
}
