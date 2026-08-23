using System.Runtime.InteropServices;
using System.Text;
using XiaoPengPDF.Core.Interfaces;

namespace XiaoPengPDF.Pdfium;

/// <summary>
/// 基于 FPDFText_* 标准 API 的文本提取器。
/// </summary>
public class PdfiumTextExtractor : IPdfTextExtractor
{
    private const string PdfiumDll = "pdfium";

    static PdfiumTextExtractor()
    {
        PdfiumNativeLoader.Initialize();
    }

    public string ExtractText(IPdfDocument document, int pageNumber)
    {
        if (document is not PdfiumDocument pdfiumDoc)
            throw new ArgumentException("Document must be a PdfiumDocument", nameof(document));

        if (pageNumber < 0 || pageNumber >= document.PageCount)
            throw new ArgumentOutOfRangeException(nameof(pageNumber), pageNumber,
                $"Page number must be between 0 and {document.PageCount - 1}.");

        lock (PdfiumNativeLoader.NativeLock)
        {
            IntPtr textPage = FPDFText_LoadPage(pdfiumDoc.Handle, pageNumber);
            if (textPage == IntPtr.Zero)
                return string.Empty;

            try
            {
                // 标准入口点是 FPDFText_CountChars / FPDFText_GetText(text, start, count, buffer)
                int charCount = FPDFText_CountChars(textPage);
                if (charCount <= 0)
                    return string.Empty;

                // GetText 写入 UTF-16 并追加一个 NUL 终止符
                byte[] buffer = new byte[(charCount + 1) * 2];
                int written = FPDFText_GetText(textPage, 0, charCount, buffer);
                if (written <= 1)
                    return string.Empty;

                // written 含末尾 NUL
                int validBytes = Math.Min((written - 1) * 2, buffer.Length);
                string text = Encoding.Unicode.GetString(buffer, 0, validBytes);

                // pdfium 用 \r 表示换行，统一规范化为 \r\n
                return text.Replace("\r\n", "\n").Replace("\r", "\r\n");
            }
            finally
            {
                FPDFText_ClosePage(textPage);
            }
        }
    }

    public string ExtractAllText(IPdfDocument document)
    {
        if (document is not PdfiumDocument)
            throw new ArgumentException("Document must be a PdfiumDocument", nameof(document));

        var sb = new StringBuilder();
        for (int i = 0; i < document.PageCount; i++)
        {
            sb.Append(ExtractText(document, i));
            sb.AppendLine();
        }
        return sb.ToString();
    }

    [DllImport(PdfiumDll, EntryPoint = "FPDFText_LoadPage", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr FPDFText_LoadPage(IntPtr document, int pageIndex);

    [DllImport(PdfiumDll, EntryPoint = "FPDFText_ClosePage", CallingConvention = CallingConvention.Cdecl)]
    private static extern void FPDFText_ClosePage(IntPtr textPage);

    [DllImport(PdfiumDll, EntryPoint = "FPDFText_CountChars", CallingConvention = CallingConvention.Cdecl)]
    private static extern int FPDFText_CountChars(IntPtr textPage);

    [DllImport(PdfiumDll, EntryPoint = "FPDFText_GetText", CallingConvention = CallingConvention.Cdecl)]
    private static extern int FPDFText_GetText(IntPtr textPage, int startIndex, int count, [Out] byte[] result);
}
