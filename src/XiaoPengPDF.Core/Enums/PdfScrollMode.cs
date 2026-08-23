namespace XiaoPengPDF.Core.Enums;

/// <summary>
/// PDF 视图排版与滚动模式
/// </summary>
public enum PdfScrollMode
{
    /// <summary>单页模式（每次显示一页）</summary>
    SinglePage,

    /// <summary>连续滚动模式（单列纵向无限滚动）</summary>
    Continuous,

    /// <summary>双页并排模式（每次显示两页对开）</summary>
    TwoPage,

    /// <summary>双页连续滚动模式（双列纵向滚动）</summary>
    TwoPageContinuous
}
