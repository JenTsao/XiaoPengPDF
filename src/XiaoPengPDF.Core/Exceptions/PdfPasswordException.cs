namespace XiaoPengPDF.Core.Exceptions;

/// <summary>
/// PDF 文档受密码保护或密码错误时抛出的异常
/// </summary>
public class PdfPasswordException : Exception
{
    public string FilePath { get; }

    public PdfPasswordException(string filePath, string message) : base(message)
    {
        FilePath = filePath;
    }

    public PdfPasswordException(string filePath, string message, Exception innerException) : base(message, innerException)
    {
        FilePath = filePath;
    }
}
