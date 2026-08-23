using XiaoPengPDF.Core.Models;

namespace XiaoPengPDF.Core.Interfaces;

public interface IPdfRenderer : IDisposable
{
    RenderedPageImage RenderPage(IPdfDocument document, int pageNumber, int width, int height, double scale);
    RenderedPageImage RenderPage(IPdfDocument document, int pageNumber, int width, int height, double scale, int rotation);
    /// <summary>在 width×height 的框内按页面纵横比渲染缩略图，返回实际尺寸。</summary>
    RenderedPageImage RenderThumbnail(IPdfDocument document, int pageNumber, int width, int height);
}
