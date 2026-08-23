using System.Runtime.InteropServices;
using XiaoPengPDF.Core.Interfaces;
using XiaoPengPDF.Core.Models;

namespace XiaoPengPDF.Pdfium;

public class PdfiumRenderer : IPdfRenderer
{
    private const string PdfiumDll = "pdfium";
    private bool _disposed;

    static PdfiumRenderer()
    {
        PdfiumNativeLoader.Initialize();
    }

    public RenderedPageImage RenderPage(IPdfDocument document, int pageNumber, int width, int height, double scale)
    {
        return RenderPage(document, pageNumber, width, height, scale, 0);
    }

    public RenderedPageImage RenderPage(IPdfDocument document, int pageNumber, int width, int height, double scale, int rotation)
    {
        ThrowIfNotPdfiumDocument(document);

        // width/height 为目标像素尺寸，scale 仅用于调用方语义；最终尺寸做上限保护防止内存爆炸。
        int renderWidth = ClampDimension((long)Math.Ceiling(width * Math.Max(scale, 0.01)));
        int renderHeight = ClampDimension((long)Math.Ceiling(height * Math.Max(scale, 0.01)));

        int pdfiumRot = (rotation == 1 || rotation == 2 || rotation == 3) ? rotation : ((rotation / 90) % 4);
        if (pdfiumRot < 0) pdfiumRot = (pdfiumRot + 4) % 4;

        ValidatePageNumber(document, pageNumber);

        lock (PdfiumNativeLoader.NativeLock)
        {
            IntPtr page = FPDF_LoadPage(((PdfiumDocument)document).Handle, pageNumber);
            if (page == IntPtr.Zero)
                throw new InvalidOperationException($"Failed to load page {pageNumber}");

            try
            {
                return new RenderedPageImage
                {
                    Pixels = RenderToBytes(page, renderWidth, renderHeight, pdfiumRot),
                    Width = renderWidth,
                    Height = renderHeight
                };
            }
            finally
            {
                FPDF_ClosePage(page);
            }
        }
    }

    public RenderedPageImage RenderThumbnail(IPdfDocument document, int pageNumber, int width, int height)
    {
        ThrowIfNotPdfiumDocument(document);
        ValidatePageNumber(document, pageNumber);

        var doc = (PdfiumDocument)document;
        lock (PdfiumNativeLoader.NativeLock)
        {
            // 按页面实际纵横比适配目标框，避免缩略图变形
            double pageWidth = Math.Max(FPDF_GetPageWidth(doc.Handle, pageNumber), 1.0);
            double pageHeight = Math.Max(FPDF_GetPageHeight(doc.Handle, pageNumber), 1.0);
            double fit = Math.Min(width / pageWidth, height / pageHeight);
            if (fit <= 0 || !double.IsFinite(fit))
                fit = 1.0;

            int renderWidth = ClampDimension((long)Math.Ceiling(pageWidth * fit));
            int renderHeight = ClampDimension((long)Math.Ceiling(pageHeight * fit));

            IntPtr page = FPDF_LoadPage(doc.Handle, pageNumber);
            if (page == IntPtr.Zero)
                throw new InvalidOperationException($"Failed to load page {pageNumber}");

            try
            {
                return new RenderedPageImage
                {
                    Pixels = RenderToBytes(page, renderWidth, renderHeight, 0),
                    Width = renderWidth,
                    Height = renderHeight
                };
            }
            finally
            {
                FPDF_ClosePage(page);
            }
        }
    }

    private static void ThrowIfNotPdfiumDocument(IPdfDocument document)
    {
        if (document is not PdfiumDocument)
            throw new ArgumentException("Document must be a PdfiumDocument", nameof(document));
    }

    private static void ValidatePageNumber(IPdfDocument document, int pageNumber)
    {
        if (pageNumber < 0 || pageNumber >= document.PageCount)
            throw new ArgumentOutOfRangeException(nameof(pageNumber), pageNumber,
                $"Page number must be between 0 and {document.PageCount - 1}.");
    }

    private static byte[] RenderToBytes(IntPtr page, int width, int height, int rotation)
    {
        IntPtr bitmap = FPDFBitmap_Create(width, height, 0);
        if (bitmap == IntPtr.Zero)
            throw new InvalidOperationException("Failed to create bitmap");

        try
        {
            // FPDFBitmap_Create 分配的缓冲区未初始化，必须先填充白色背景，否则页面底色为随机内存/黑色
            FPDFBitmap_FillRect(bitmap, 0, 0, width, height, unchecked((uint)0xFFFFFFFF));

            FPDF_RenderPageBitmap(bitmap, page, 0, 0, width, height, rotation, FPDF_ANNOT | FPDF_LCD_TEXT);

            IntPtr buffer = FPDFBitmap_GetBuffer(bitmap);
            if (buffer == IntPtr.Zero)
                throw new InvalidOperationException("Failed to get bitmap buffer");

            int stride = FPDFBitmap_GetStride(bitmap);
            int expectedStride = width * 4;
            var result = new byte[width * height * 4];

            if (stride == expectedStride)
            {
                Marshal.Copy(buffer, result, 0, result.Length);
            }
            else
            {
                for (int y = 0; y < height; y++)
                {
                    Marshal.Copy(buffer + y * stride, result, y * expectedStride, expectedStride);
                }
            }

            // pdfium 输出 BGRx，转 RGBA 并强制不透明 alpha
            for (int i = 0; i < result.Length; i += 4)
            {
                (result[i], result[i + 2]) = (result[i + 2], result[i]);
                result[i + 3] = 0xFF;
            }

            return result;
        }
        finally
        {
            FPDFBitmap_Destroy(bitmap);
        }
    }

    private static int ClampDimension(long value)
    {
        const int MaxDimension = 16384;
        if (value < 1) return 1;
        if (value > MaxDimension) return MaxDimension;
        return (int)value;
    }

    [DllImport(PdfiumDll, EntryPoint = "FPDF_LoadPage", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr FPDF_LoadPage(IntPtr document, int pageIndex);

    [DllImport(PdfiumDll, EntryPoint = "FPDF_ClosePage", CallingConvention = CallingConvention.Cdecl)]
    private static extern void FPDF_ClosePage(IntPtr page);

    [DllImport(PdfiumDll, EntryPoint = "FPDF_GetPageWidth", CallingConvention = CallingConvention.Cdecl)]
    private static extern double FPDF_GetPageWidth(IntPtr document, int pageIndex);

    [DllImport(PdfiumDll, EntryPoint = "FPDF_GetPageHeight", CallingConvention = CallingConvention.Cdecl)]
    private static extern double FPDF_GetPageHeight(IntPtr document, int pageIndex);

    [DllImport(PdfiumDll, EntryPoint = "FPDFBitmap_Create", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr FPDFBitmap_Create(int width, int height, int flags);

    [DllImport(PdfiumDll, EntryPoint = "FPDFBitmap_Destroy", CallingConvention = CallingConvention.Cdecl)]
    private static extern void FPDFBitmap_Destroy(IntPtr bitmap);

    [DllImport(PdfiumDll, EntryPoint = "FPDFBitmap_FillRect", CallingConvention = CallingConvention.Cdecl)]
    private static extern void FPDFBitmap_FillRect(IntPtr bitmap, int left, int top, int width, int height, uint color);

    private const int FPDF_ANNOT = 0x01;
    private const int FPDF_LCD_TEXT = 0x02;

    [DllImport(PdfiumDll, EntryPoint = "FPDF_RenderPageBitmap", CallingConvention = CallingConvention.Cdecl)]
    private static extern void FPDF_RenderPageBitmap(
        IntPtr bitmap,
        IntPtr page,
        int start_x,
        int start_y,
        int size_x,
        int size_y,
        int rotation,
        int flags);

    /// <summary>
    /// 原生签名返回 void*，绝不能声明为 byte[] 返回值（marshaler 会尝试 CoTaskMemFree 导致崩溃）。
    /// </summary>
    [DllImport(PdfiumDll, EntryPoint = "FPDFBitmap_GetBuffer", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr FPDFBitmap_GetBuffer(IntPtr bitmap);

    [DllImport(PdfiumDll, EntryPoint = "FPDFBitmap_GetStride", CallingConvention = CallingConvention.Cdecl)]
    private static extern int FPDFBitmap_GetStride(IntPtr bitmap);

    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
        }
        GC.SuppressFinalize(this);
    }
}
