using XiaoPengPDF.Core.Interfaces;
using XiaoPengPDF.Core.Models;
using XiaoPengPDF.Pdfium;

namespace XiaoPengPDF.Services;

public class PdfDocumentService
{
    private IPdfRenderer? _renderer;
    private IPdfTextExtractor? _textExtractor;
    private IPdfOutlineProvider? _outlineProvider;
    private IPdfSearchService? _searchService;
    private readonly PdfPageCache _pageCache = new(maxCapacity: 40);

    public IPdfDocument? CurrentDocument { get; private set; }
    public PdfPageCache PageCache => _pageCache;

    public void LoadDocument(string filePath, string? password = null)
    {
        CloseDocument();

        var pdfiumDoc = new PdfiumDocument(filePath, password);
        CurrentDocument = pdfiumDoc;

        _renderer = new PdfiumRenderer();
        _textExtractor = new PdfiumTextExtractor();
        _outlineProvider = new PdfiumOutlineProvider();
        _searchService = new PdfiumSearchService();
        _pageCache.Clear();
    }

    public IPdfRenderer Renderer => _renderer ?? throw new InvalidOperationException("No document loaded");
    public IPdfTextExtractor TextExtractor => _textExtractor ?? throw new InvalidOperationException("No document loaded");
    public IPdfOutlineProvider OutlineProvider => _outlineProvider ?? throw new InvalidOperationException("No document loaded");
    public IPdfSearchService SearchService => _searchService ?? throw new InvalidOperationException("No document loaded");

    public void CloseDocument()
    {
        _pageCache.Clear();
        CurrentDocument?.Dispose();
        CurrentDocument = null;
        _renderer?.Dispose();
        _renderer = null;
        _textExtractor = null;
        _outlineProvider = null;
        _searchService = null;
    }
}
