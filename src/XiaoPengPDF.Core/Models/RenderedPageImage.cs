namespace XiaoPengPDF.Core.Models;

/// <summary>RGBA8888 渲染结果及其实际像素尺寸。</summary>
public class RenderedPageImage
{
    public byte[] Pixels { get; init; } = Array.Empty<byte>();
    public int Width { get; init; }
    public int Height { get; init; }
}
