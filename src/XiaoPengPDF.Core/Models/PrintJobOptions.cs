using XiaoPengPDF.Core.Enums;

namespace XiaoPengPDF.Core.Models;

/// <summary>
/// 打印作业参数配置
/// </summary>
public class PrintJobOptions
{
    /// <summary>目标打印机名称</summary>
    public string PrinterName { get; set; } = "";

    /// <summary>打印份数（1-99）</summary>
    public int Copies { get; set; } = 1;

    /// <summary>逐份打印</summary>
    public bool Collate { get; set; } = true;

    /// <summary>页面范围模式</summary>
    public PrintRangeMode RangeMode { get; set; } = PrintRangeMode.AllPages;

    /// <summary>自定义页码范围表达式（如 "1-5, 8, 10"）</summary>
    public string CustomPageRange { get; set; } = "";

    /// <summary>纸张方向</summary>
    public PrintOrientation Orientation { get; set; } = PrintOrientation.Auto;

    /// <summary>打印栅格化质量 DPI（默认 300）</summary>
    public int Dpi { get; set; } = 300;
}
