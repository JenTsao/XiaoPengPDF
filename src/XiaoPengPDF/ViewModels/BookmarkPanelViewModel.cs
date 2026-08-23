using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using XiaoPengPDF.Core.Models;
using XiaoPengPDF.Services;

namespace XiaoPengPDF.ViewModels;

public partial class BookmarkItemViewModel : ViewModelBase
{
    private readonly PdfBookmark _bookmark;
    private readonly BookmarkService _bookmarkService;
    private readonly System.Action<int> _onNavigate;
    private readonly System.Action<BookmarkItemViewModel> _removeFromUi;

    [ObservableProperty]
    private string _title = "";

    [ObservableProperty]
    private string _pageInfo = "";

    public BookmarkItemViewModel(
        PdfBookmark bookmark,
        BookmarkService bookmarkService,
        System.Action<int> onNavigate,
        System.Action<BookmarkItemViewModel> removeFromUi)
    {
        _bookmark = bookmark;
        _bookmarkService = bookmarkService;
        _onNavigate = onNavigate;
        _removeFromUi = removeFromUi;
        Title = bookmark.Title;
        PageInfo = $"第 {bookmark.PageNumber} 页";
    }

    public int PageNumber => _bookmark.PageNumber;

    [RelayCommand]
    private void Navigate()
    {
        if (_onNavigate != null && _bookmark.PageNumber >= 1)
        {
            _onNavigate(_bookmark.PageNumber);
        }
    }

    [RelayCommand]
    private async Task Remove()
    {
        // 先持久化删除，再从 UI 集合移除（原实现只删文件，列表项残留）
        await _bookmarkService.RemoveBookmarkAsync(_bookmark.Id);
        _removeFromUi?.Invoke(this);
    }
}

public partial class BookmarkPanelViewModel : ViewModelBase
{
    private readonly BookmarkService _bookmarkService;
    private readonly System.Func<string> _getCurrentFilePath;
    private readonly System.Func<int> _getCurrentPage;
    private readonly System.Action<int> _onNavigateToPage;
    private string _currentFilePath = "";

    [ObservableProperty]
    private ObservableCollection<BookmarkItemViewModel> _bookmarks = new();

    [ObservableProperty]
    private bool _hasBookmarks = false;

    /// <param name="getCurrentPage">添加书签时取当前页码（原实现硬编码第 1 页）。</param>
    public BookmarkPanelViewModel(
        BookmarkService bookmarkService,
        System.Func<string> getCurrentFilePath,
        System.Func<int> getCurrentPage,
        System.Action<int> onNavigateToPage)
    {
        _bookmarkService = bookmarkService;
        _getCurrentFilePath = getCurrentFilePath;
        _getCurrentPage = getCurrentPage;
        _onNavigateToPage = onNavigateToPage;
    }

    public Task LoadBookmarksAsync(string filePath)
    {
        _currentFilePath = filePath;
        return RefreshCoreAsync();
    }

    private async Task RefreshCoreAsync()
    {
        var path = _currentFilePath;
        var loaded = string.IsNullOrEmpty(path)
            ? new List<PdfBookmark>()
            : await _bookmarkService.GetBookmarksAsync(path);

        if (!string.Equals(path, _currentFilePath, StringComparison.OrdinalIgnoreCase))
            return; // 期间又切换了文档

        Bookmarks.Clear();
        foreach (var b in loaded)
        {
            Bookmarks.Add(CreateItem(b));
        }
        HasBookmarks = Bookmarks.Count > 0;
    }

    private BookmarkItemViewModel CreateItem(PdfBookmark bookmark)
    {
        return new BookmarkItemViewModel(bookmark, _bookmarkService, _onNavigateToPage, RemoveFromCollection);
    }

    private void RemoveFromCollection(BookmarkItemViewModel item)
    {
        Bookmarks.Remove(item);
        HasBookmarks = Bookmarks.Count > 0;
    }

    [RelayCommand]
    private async Task AddBookmark()
    {
        var filePath = _getCurrentFilePath();
        if (string.IsNullOrEmpty(filePath))
        {
            return;
        }

        int currentPage = Math.Max(_getCurrentPage(), 1);

        var bookmark = new PdfBookmark
        {
            FilePath = filePath,
            PageNumber = currentPage,
            Title = $"书签 {Bookmarks.Count + 1}（第 {currentPage} 页）"
        };

        await _bookmarkService.AddBookmarkAsync(bookmark);
        Bookmarks.Add(CreateItem(bookmark));
        HasBookmarks = true;
    }

    public void Reset()
    {
        _currentFilePath = "";
        Bookmarks.Clear();
        HasBookmarks = false;
    }

    public void Refresh()
    {
        _ = RefreshCoreAsync();
    }
}
