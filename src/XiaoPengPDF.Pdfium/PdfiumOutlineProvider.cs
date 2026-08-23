using System.Runtime.InteropServices;
using System.Text;
using XiaoPengPDF.Core.Interfaces;
using XiaoPengPDF.Core.Models;

namespace XiaoPengPDF.Pdfium;

/// <summary>
/// 基于 FPDFBookmark_GetFirstChild/GetNextSibling 的书签树遍历。
/// </summary>
public class PdfiumOutlineProvider : IPdfOutlineProvider
{
    private const string PdfiumDll = "pdfium";

    static PdfiumOutlineProvider()
    {
        PdfiumNativeLoader.Initialize();
    }

    public List<PdfOutline> GetOutline(IPdfDocument document)
    {
        if (document is not PdfiumDocument pdfiumDoc)
            throw new ArgumentException("Document must be a PdfiumDocument", nameof(document));

        lock (PdfiumNativeLoader.NativeLock)
        {
            var outlines = new List<PdfOutline>();
            CollectChildren(pdfiumDoc.Handle, IntPtr.Zero, outlines, 0);
            return outlines;
        }
    }

    private static void CollectChildren(IntPtr document, IntPtr parent, List<PdfOutline> output, int depth)
    {
        // 防御畸形文档导致的无限递归
        if (depth > 64)
            return;

        // parent = IntPtr.Zero 表示取根级第一个书签
        IntPtr bookmark = FPDFBookmark_GetFirstChild(document, parent);
        while (bookmark != IntPtr.Zero)
        {
            var item = new PdfOutline
            {
                Title = GetBookmarkTitle(bookmark),
                PageNumber = GetBookmarkPageNumber(document, bookmark),
                YPosition = 0
            };

            // 深度优先收集子节点，保持大纲层级
            CollectChildren(document, bookmark, item.Children, depth + 1);

            output.Add(item);
            bookmark = FPDFBookmark_GetNextSibling(document, bookmark);
        }
    }

    private static string GetBookmarkTitle(IntPtr bookmark)
    {
        // 返回值包含末尾 NUL 字符数
        uint length = FPDFBookmark_GetTitle(bookmark, null, 0);
        if (length <= 1)
            return string.Empty;

        byte[] buffer = new byte[length * 2];
        uint written = FPDFBookmark_GetTitle(bookmark, buffer, length);
        if (written <= 1)
            return string.Empty;

        int validBytes = (int)Math.Min((written - 1) * 2, buffer.Length);
        return Encoding.Unicode.GetString(buffer, 0, validBytes).Trim();
    }

    private static int GetBookmarkPageNumber(IntPtr document, IntPtr bookmark)
    {
        IntPtr dest = FPDFBookmark_GetDest(document, bookmark);
        if (dest == IntPtr.Zero)
        {
            // 目标可能通过 action 表达
            IntPtr action = FPDFBookmark_GetAction(bookmark);
            if (action != IntPtr.Zero)
                dest = FPDFAction_GetDest(document, action);
        }

        if (dest == IntPtr.Zero)
            return -1; // 无有效目标（如指向 URI 的书签）

        int index = FPDFDest_GetPageIndex(document, dest);
        return index >= 0 ? index : -1;
    }

    [DllImport(PdfiumDll, EntryPoint = "FPDFBookmark_GetFirstChild", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr FPDFBookmark_GetFirstChild(IntPtr document, IntPtr bookmark);

    [DllImport(PdfiumDll, EntryPoint = "FPDFBookmark_GetNextSibling", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr FPDFBookmark_GetNextSibling(IntPtr document, IntPtr bookmark);

    /// <summary>返回标题字符数（含 NUL）；buffer 为 NULL 时返回所需长度。</summary>
    [DllImport(PdfiumDll, EntryPoint = "FPDFBookmark_GetTitle", CallingConvention = CallingConvention.Cdecl)]
    private static extern uint FPDFBookmark_GetTitle(IntPtr bookmark, [Out] byte[]? buffer, uint length);

    [DllImport(PdfiumDll, EntryPoint = "FPDFBookmark_GetDest", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr FPDFBookmark_GetDest(IntPtr document, IntPtr bookmark);

    [DllImport(PdfiumDll, EntryPoint = "FPDFBookmark_GetAction", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr FPDFBookmark_GetAction(IntPtr bookmark);

    [DllImport(PdfiumDll, EntryPoint = "FPDFAction_GetDest", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr FPDFAction_GetDest(IntPtr document, IntPtr action);

    [DllImport(PdfiumDll, EntryPoint = "FPDFDest_GetPageIndex", CallingConvention = CallingConvention.Cdecl)]
    private static extern int FPDFDest_GetPageIndex(IntPtr document, IntPtr dest);
}
