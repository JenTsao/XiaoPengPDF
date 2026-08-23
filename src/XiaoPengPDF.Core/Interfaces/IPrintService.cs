using XiaoPengPDF.Core.Models;

namespace XiaoPengPDF.Core.Interfaces;

/// <summary>
/// 跨平台 PDF 打印服务接口
/// </summary>
public interface IPrintService
{
    /// <summary>
    /// 获取当前系统已安装的打印机列表。
    /// </summary>
    IReadOnlyList<PrinterInfo> GetInstalledPrinters();

    /// <summary>
    /// 获取当前系统的默认打印机。
    /// </summary>
    PrinterInfo? GetDefaultPrinter();

    /// <summary>
    /// 解析自定义页码范围表达式（如 "1-3, 5, 8-10"）。
    /// </summary>
    IReadOnlyList<int> ParsePageRange(string rangeString, int totalPages);

    /// <summary>
    /// 执行异步打印作业。
    /// </summary>
    Task<bool> PrintAsync(
        IPdfDocument doc,
        IPdfRenderer renderer,
        string filePath,
        PrintJobOptions options,
        IProgress<double>? progress = null,
        CancellationToken ct = default);
}
