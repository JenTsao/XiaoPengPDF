namespace XiaoPengPDF.Core.Models;

/// <summary>
/// 系统打印机信息
/// </summary>
public class PrinterInfo
{
    public string Name { get; set; } = "";
    public bool IsDefault { get; set; }
    public string DriverName { get; set; } = "";
    public bool IsOnline { get; set; } = true;

    public string DisplayName => IsDefault ? $"{Name} (默认)" : Name;

    public override string ToString() => DisplayName;
}
