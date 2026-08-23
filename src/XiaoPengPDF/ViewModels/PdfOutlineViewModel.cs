using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using XiaoPengPDF.Services;
using XiaoPengPDF.Core.Models;
using XiaoPengPDF.Infrastructure.Logging;

namespace XiaoPengPDF.ViewModels;

public partial class OutlineItemViewModel : ViewModelBase
{
    [ObservableProperty]
    private string _title = "";

    [ObservableProperty]
    private int _pageNumber;

    [ObservableProperty]
    private double _yPosition;

    [ObservableProperty]
    private ObservableCollection<OutlineItemViewModel> _children = new();

    [ObservableProperty]
    private bool _isExpanded = true;
}

public partial class PdfOutlineViewModel : ViewModelBase
{
    private readonly PdfDocumentService _documentService;
    private readonly System.Action<int>? _onNavigateToPage;

    [ObservableProperty]
    private ObservableCollection<OutlineItemViewModel> _outlineItems = new();

    [ObservableProperty]
    private bool _hasOutline = false;

    /// <summary>TreeView.SelectedItem 双向绑定目标。</summary>
    [ObservableProperty]
    private OutlineItemViewModel? _selectedOutlineItem;

    public PdfOutlineViewModel(PdfDocumentService documentService, System.Action<int>? onNavigateToPage = null)
    {
        _documentService = documentService;
        _onNavigateToPage = onNavigateToPage;
    }

    public void LoadDocument(PdfDocumentService documentService)
    {
        if (documentService.CurrentDocument == null) return;

        OutlineItems.Clear();
        SelectedOutlineItem = null;

        try
        {
            var outline = documentService.OutlineProvider.GetOutline(documentService.CurrentDocument);
            HasOutline = outline.Count > 0;

            foreach (var item in outline)
            {
                OutlineItems.Add(ConvertToOutlineItem(item));
            }
        }
        catch (Exception ex)
        {
            LoggingService.Error("Failed to load PDF outline", ex);
            HasOutline = false;
        }
    }

    public void Reset()
    {
        OutlineItems.Clear();
        SelectedOutlineItem = null;
        HasOutline = false;
    }

    partial void OnSelectedOutlineItemChanged(OutlineItemViewModel? value)
    {
        if (value is { } item && item.PageNumber >= 1)
        {
            _onNavigateToPage?.Invoke(item.PageNumber);
        }
    }

    private OutlineItemViewModel ConvertToOutlineItem(PdfOutline item)
    {
        var vm = new OutlineItemViewModel
        {
            // pdfium 返回 0-based 页索引，统一转为 1-based 展示与跳转（原实现直接显示"第 0 页"）
            Title = string.IsNullOrWhiteSpace(item.Title) ? "未命名" : item.Title,
            PageNumber = item.PageNumber + 1,
            YPosition = item.YPosition
        };

        foreach (var child in item.Children)
        {
            vm.Children.Add(ConvertToOutlineItem(child));
        }

        return vm;
    }
}
