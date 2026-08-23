namespace XiaoPengPDF.Core.Enums;

/// <summary>
/// 打印页面范围模式
/// </summary>
public enum PrintRangeMode
{
    /// <summary>全部页面</summary>
    AllPages,

    /// <summary>仅当前页</summary>
    CurrentPage,

    /// <summary>自定义页码范围（如 1-5, 8, 11-13）</summary>
    CustomRange
}
