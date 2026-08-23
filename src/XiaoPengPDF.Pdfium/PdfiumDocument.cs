using System.Runtime.InteropServices;
using XiaoPengPDF.Core.Interfaces;
using XiaoPengPDF.Core.Models;

namespace XiaoPengPDF.Pdfium;

public class PdfiumDocument : IPdfDocument, IDisposable
{
    private const string PdfiumDll = "pdfium";
    private readonly IntPtr _document;
    private bool _disposed;

    public string FilePath { get; }
    public int PageCount { get; }

    internal IntPtr Handle
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _document;
        }
    }

    static PdfiumDocument()
    {
        PdfiumNativeLoader.Initialize();
    }

    public PdfiumDocument(string filePath, string? password = null)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("File path must not be empty", nameof(filePath));

        FilePath = Path.GetFullPath(filePath);

        lock (PdfiumNativeLoader.NativeLock)
        {
            // FPDF_LoadDocument 的 password 参数是 FPDF_BYTESTRING (UTF-8)，不是宽字符串
            _document = FPDF_LoadDocument(FilePath, password);

            if (_document == IntPtr.Zero)
            {
                int errorCode = FPDF_GetLastError();
                if (errorCode == 5)
                {
                    throw new XiaoPengPDF.Core.Exceptions.PdfPasswordException(FilePath, "文档受密码保护，请输入密码。");
                }

                string errorMsg = errorCode switch
                {
                    1 => "Unknown error",
                    2 => "File not found or cannot be opened",
                    3 => "Permission denied",
                    4 => "File format error",
                    _ => $"Error code: {errorCode}"
                };
                throw new InvalidOperationException($"Failed to load PDF document: {filePath}. {errorMsg}");
            }

            PageCount = Math.Max(FPDF_GetPageCount(_document), 0);
        }
    }

    public PdfPage GetPage(int pageNumber)
    {
        if (pageNumber < 0 || pageNumber >= PageCount)
            throw new ArgumentOutOfRangeException(nameof(pageNumber));

        lock (PdfiumNativeLoader.NativeLock)
        {
            return new PdfPage
            {
                PageNumber = pageNumber,
                Width = FPDF_GetPageWidth(Handle, pageNumber),
                Height = FPDF_GetPageHeight(Handle, pageNumber),
                Rotation = FPDF_GetPageRotation(Handle, pageNumber)
            };
        }
    }

    /// <summary>
    /// 本应用为只读阅读器，不实现写回。pdfium 保存需要 FPDF_SaveAsCopy + 自定义 FPDF_FILEWRITE，
    /// 原代码调用的 FPDF_SaveDocument(document, path) 入口点并不存在。
    /// </summary>
    public void Save()
    {
        throw new NotSupportedException("Saving documents is not supported by this reader.");
    }

    public void Close()
    {
        Dispose();
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    ~PdfiumDocument()
    {
        Dispose(false);
    }

    private void Dispose(bool disposing)
    {
        if (_disposed)
            return;

        lock (PdfiumNativeLoader.NativeLock)
        {
            if (_document != IntPtr.Zero)
            {
                FPDF_CloseDocument(_document);
            }
        }

        _disposed = true;
    }

    [DllImport(PdfiumDll, EntryPoint = "FPDF_LoadDocument", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    private static extern IntPtr FPDF_LoadDocument([MarshalAs(UnmanagedType.LPUTF8Str)] string filePath, [MarshalAs(UnmanagedType.LPUTF8Str)] string? password);

    [DllImport(PdfiumDll, EntryPoint = "FPDF_GetLastError", CallingConvention = CallingConvention.Cdecl)]
    private static extern int FPDF_GetLastError();

    [DllImport(PdfiumDll, EntryPoint = "FPDF_GetPageCount", CallingConvention = CallingConvention.Cdecl)]
    private static extern int FPDF_GetPageCount(IntPtr document);

    [DllImport(PdfiumDll, EntryPoint = "FPDF_GetPageWidth", CallingConvention = CallingConvention.Cdecl)]
    private static extern double FPDF_GetPageWidth(IntPtr document, int pageIndex);

    [DllImport(PdfiumDll, EntryPoint = "FPDF_GetPageHeight", CallingConvention = CallingConvention.Cdecl)]
    private static extern double FPDF_GetPageHeight(IntPtr document, int pageIndex);

    [DllImport(PdfiumDll, EntryPoint = "FPDF_GetPageRotation", CallingConvention = CallingConvention.Cdecl)]
    private static extern int FPDF_GetPageRotation(IntPtr document, int pageIndex);

    [DllImport(PdfiumDll, EntryPoint = "FPDF_CloseDocument", CallingConvention = CallingConvention.Cdecl)]
    private static extern void FPDF_CloseDocument(IntPtr document);
}
