using System.Runtime.InteropServices;
using XiaoPengPDF.Core.Interfaces;
using XiaoPengPDF.Core.Models;

namespace XiaoPengPDF.Pdfium;

/// <summary>
/// 基于 FPDFText_Find* 标准 API 的文本搜索。
/// </summary>
public class PdfiumSearchService : IPdfSearchService
{
    private const string PdfiumDll = "pdfium";

    // pdfium 搜索 flags
    private const uint FPDF_MATCHCASE = 0x00000001;
    private const uint FPDF_MATCHWHOLEWORD = 0x00000002;

    static PdfiumSearchService()
    {
        PdfiumNativeLoader.Initialize();
    }

    public List<PdfSearchResult> Search(IPdfDocument document, string query, bool caseSensitive = false)
    {
        if (document is not PdfiumDocument)
            throw new ArgumentException("Document must be a PdfiumDocument", nameof(document));

        var results = new List<PdfSearchResult>();
        for (int i = 0; i < document.PageCount; i++)
        {
            results.AddRange(SearchPage(document, i, query, caseSensitive));
        }
        return results;
    }

    public List<PdfSearchResult> SearchPage(IPdfDocument document, int pageNumber, string query, bool caseSensitive = false)
    {
        if (document is not PdfiumDocument pdfiumDoc)
            throw new ArgumentException("Document must be a PdfiumDocument", nameof(document));

        var results = new List<PdfSearchResult>();

        if (string.IsNullOrEmpty(query))
            return results;

        if (pageNumber < 0 || pageNumber >= document.PageCount)
            throw new ArgumentOutOfRangeException(nameof(pageNumber), pageNumber,
                $"Page number must be between 0 and {document.PageCount - 1}.");

        lock (PdfiumNativeLoader.NativeLock)
        {
            IntPtr textPage = FPDFText_LoadPage(pdfiumDoc.Handle, pageNumber);
            if (textPage == IntPtr.Zero)
                return results;

            IntPtr searchHandle = IntPtr.Zero;
            try
            {
                // FindStart 签名: (text_page, findwhat, flags, start_index) —— 原 3 参调用会读越界参数
                uint flags = caseSensitive ? FPDF_MATCHCASE : 0;
                searchHandle = FPDFText_FindStart(textPage, query, flags, 0);
                if (searchHandle == IntPtr.Zero)
                    return results;

                double pageWidth = Math.Max(FPDF_GetPageWidth(pdfiumDoc.Handle, pageNumber), 1.0);
                double pageHeight = Math.Max(FPDF_GetPageHeight(pdfiumDoc.Handle, pageNumber), 1.0);

                while (FPDFText_FindNext(searchHandle))
                {
                    int startIndex = FPDFText_GetSchResultIndex(searchHandle);
                    int length = FPDFText_GetMatchLength(searchHandle);
                    if (length <= 0)
                        continue;

                    var result = new PdfSearchResult
                    {
                        PageNumber = pageNumber,
                        StartIndex = startIndex,
                        Length = length,
                        Text = FPDFText_GetCroppedTextSafe(textPage, startIndex, length),
                        X = 0,
                        Y = 0,
                        Width = 0,
                        Height = 0
                    };

                    FillFirstRect(textPage, startIndex, length, pageHeight, result);

                    results.Add(result);
                }
            }
            finally
            {
                if (searchHandle != IntPtr.Zero)
                    FPDFText_FindClose(searchHandle);
                FPDFText_ClosePage(textPage); // 标准入口点是 FPDFText_ClosePage，原代码的 ClosePageText 不存在
            }
        }

        return results;
    }

    /// <summary>把第一个匹配矩形（页面坐标系，左下原点）转换为左上原点的显示坐标。</summary>
    private static void FillFirstRect(IntPtr textPage, int startIndex, int length, double pageHeight, PdfSearchResult result)
    {
        int rectCount = FPDFText_CountRects(textPage, startIndex, length);
        if (rectCount <= 0)
            return;

        int ok = FPDFText_GetRect(textPage, 0, out double left, out double top, out double right, out double bottom);
        if (ok == 0)
            return;

        result.X = left;
        result.Y = pageHeight - top;      // 转换为左上原点
        result.Width = right - left;
        result.Height = top - bottom;
    }

    [DllImport(PdfiumDll, EntryPoint = "FPDFText_LoadPage", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr FPDFText_LoadPage(IntPtr document, int pageIndex);

    [DllImport(PdfiumDll, EntryPoint = "FPDFText_ClosePage", CallingConvention = CallingConvention.Cdecl)]
    private static extern void FPDFText_ClosePage(IntPtr textPage);

    [DllImport(PdfiumDll, EntryPoint = "FPDF_GetPageWidth", CallingConvention = CallingConvention.Cdecl)]
    private static extern double FPDF_GetPageWidth(IntPtr document, int pageIndex);

    [DllImport(PdfiumDll, EntryPoint = "FPDF_GetPageHeight", CallingConvention = CallingConvention.Cdecl)]
    private static extern double FPDF_GetPageHeight(IntPtr document, int pageIndex);

    [DllImport(PdfiumDll, EntryPoint = "FPDFText_FindStart", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
    private static extern IntPtr FPDFText_FindStart(IntPtr textPage, [MarshalAs(UnmanagedType.LPWStr)] string query, uint flags, int startIndex);

    [DllImport(PdfiumDll, EntryPoint = "FPDFText_FindNext", CallingConvention = CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool FPDFText_FindNext(IntPtr handle);

    [DllImport(PdfiumDll, EntryPoint = "FPDFText_GetSchResultIndex", CallingConvention = CallingConvention.Cdecl)]
    private static extern int FPDFText_GetSchResultIndex(IntPtr handle);

    [DllImport(PdfiumDll, EntryPoint = "FPDFText_GetMatchLength", CallingConvention = CallingConvention.Cdecl)]
    private static extern int FPDFText_GetMatchLength(IntPtr handle);

    [DllImport(PdfiumDll, EntryPoint = "FPDFText_FindClose", CallingConvention = CallingConvention.Cdecl)]
    private static extern void FPDFText_FindClose(IntPtr handle);

    [DllImport(PdfiumDll, EntryPoint = "FPDFText_CountRects", CallingConvention = CallingConvention.Cdecl)]
    private static extern int FPDFText_CountRects(IntPtr textPage, int start, int count);

    [DllImport(PdfiumDll, EntryPoint = "FPDFText_GetRect", CallingConvention = CallingConvention.Cdecl)]
    private static extern int FPDFText_GetRect(IntPtr textPage, int rectIndex,
        out double left, out double top, out double right, out double bottom);

    [DllImport(PdfiumDll, EntryPoint = "FPDFText_GetText", CallingConvention = CallingConvention.Cdecl)]
    private static extern int FPDFText_GetText(IntPtr textPage, int startIndex, int count, [Out] byte[] result);

    /// <summary>提取匹配片段文本用于展示，失败时返回空串。</summary>
    private static string FPDFText_GetCroppedTextSafe(IntPtr textPage, int startIndex, int length)
    {
        try
        {
            byte[] buffer = new byte[(length + 1) * 2];
            int written = FPDFText_GetText(textPage, startIndex, length, buffer);
            if (written <= 1)
                return string.Empty;
            int validBytes = Math.Min((written - 1) * 2, buffer.Length);
            return System.Text.Encoding.Unicode.GetString(buffer, 0, validBytes);
        }
        catch
        {
            return string.Empty;
        }
    }
}
