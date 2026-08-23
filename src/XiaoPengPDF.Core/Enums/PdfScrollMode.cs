namespace XiaoPengPDF.Core.Enums;

/// <summary>
/// PDF 视图排版与滚动模式
/// </summary>
public enum PdfScrollMode
{
    /// <summary>单页模式（每次显示一页）</summary>
    SinglePage,

    /// <summary>连续纵向滚动模式（单列纵向无限滚动）</summary>
    Continuous,

    /// <summary>双页并排模式（每次显示两页对开：1-2, 3-4）</summary>
    TwoPage,

    /// <summary>双页连续滚动模式（双列纵向滚动）</summary>
    TwoPageContinuous,

    /// <summary>书籍模式（第 1 页为独立封面居中，后续 2-3、4-5 双页对开）</summary>
    Book,

    /// <summary>横向连续滚动模式（所有页面水平横向滚动，适合漫画、画册与宽屏浏览）</summary>
    HorizontalContinuous
}
