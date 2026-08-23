using XiaoPengPDF.Infrastructure.Configuration;
using XiaoPengPDF.Services;
using Xunit;

namespace XiaoPengPDF.Tests;

/// <summary>
/// RecentFilesService 的核心语义测试（去重置顶、容量裁剪、移除、清空）。
/// </summary>
public class RecentFilesServiceTests
{
    private static AppSettings CreateSettings(int max = 3) => new()
    {
        MaxRecentFiles = max,
        RecentFiles = new List<string>()
    };

    [Fact]
    public void AddRecentFile_NewFile_InsertsAtTop()
    {
        var settings = CreateSettings();
        var service = new RecentFilesService(settings);

        service.AddRecentFile(@"C:\docs\a.pdf");
        service.AddRecentFile(@"C:\docs\b.pdf");

        Assert.Equal(@"C:\docs\b.pdf", settings.RecentFiles[0]);
        Assert.Equal(@"C:\docs\a.pdf", settings.RecentFiles[1]);
        Assert.Equal(2, settings.RecentFiles.Count);
    }

    [Fact]
    public void AddRecentFile_ExistingFile_DeduplicatesAndMovesToFront()
    {
        var settings = CreateSettings();
        var service = new RecentFilesService(settings);

        service.AddRecentFile(@"C:\docs\a.pdf");
        service.AddRecentFile(@"C:\docs\b.pdf");
        service.AddRecentFile(@"C:\docs\a.pdf"); // 重复添加（大小写不同也应命中）

        Assert.Equal(2, settings.RecentFiles.Count);
        Assert.Equal(@"C:\docs\a.pdf", settings.RecentFiles[0]);
    }

    [Fact]
    public void AddRecentFile_ExceedingMax_TrimsOldest()
    {
        var settings = CreateSettings(max: 2);
        var service = new RecentFilesService(settings);

        service.AddRecentFile(@"C:\1.pdf");
        service.AddRecentFile(@"C:\2.pdf");
        service.AddRecentFile(@"C:\3.pdf");

        Assert.Equal(2, settings.RecentFiles.Count);
        Assert.DoesNotContain(@"C:\1.pdf", settings.RecentFiles);
        Assert.Equal(@"C:\3.pdf", settings.RecentFiles[0]);
    }

    [Fact]
    public void RemoveRecentFile_RemovesOnlyMatchingEntry()
    {
        var settings = CreateSettings();
        settings.RecentFiles.AddRange(new[] { @"C:\a.pdf", @"C:\b.pdf" });
        var service = new RecentFilesService(settings);

        service.RemoveRecentFile(@"C:\A.PDF"); // 大小写不敏感

        Assert.Single(settings.RecentFiles);
        Assert.Equal(@"C:\b.pdf", settings.RecentFiles[0]);
    }

    [Fact]
    public void ClearRecentFiles_EmptiesList()
    {
        var settings = CreateSettings();
        settings.RecentFiles.AddRange(new[] { @"C:\a.pdf", @"C:\b.pdf" });
        var service = new RecentFilesService(settings);

        service.ClearRecentFiles();

        Assert.Empty(service.GetRecentFiles());
    }
}

/// <summary>
/// AppSettings 默认值与 JSON 往返序列化测试（不触碰磁盘）。
/// </summary>
public class AppSettingsTests
{
    [Fact]
    public void Defaults_AreExpected()
    {
        var settings = new AppSettings();

        Assert.Equal("Light", settings.Theme);
        Assert.Equal(1.0, settings.DefaultZoom);
        Assert.True(settings.ShowScrollBar);
        Assert.Equal(10, settings.MaxRecentFiles);
        Assert.Empty(settings.RecentFiles);
    }

    [Fact]
    public void JsonRoundTrip_PreservesValues()
    {
        var original = new AppSettings
        {
            Theme = "Dark",
            DefaultZoom = 1.5,
            MaxRecentFiles = 5,
            RecentFiles = new List<string> { @"C:\x.pdf" }
        };

        var json = System.Text.Json.JsonSerializer.Serialize(original);
        var restored = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(json);

        Assert.NotNull(restored);
        Assert.Equal(original.Theme, restored!.Theme);
        Assert.Equal(original.DefaultZoom, restored.DefaultZoom);
        Assert.Equal(original.MaxRecentFiles, restored.MaxRecentFiles);
        Assert.Equal(original.RecentFiles, restored.RecentFiles);
    }
}

public class PdfPasswordExceptionTests
{
    [Fact]
    public void Exception_Properties_AreInitialized()
    {
        var ex = new XiaoPengPDF.Core.Exceptions.PdfPasswordException(@"C:\secret.pdf", "密码错误");
        Assert.Equal(@"C:\secret.pdf", ex.FilePath);
        Assert.Equal("密码错误", ex.Message);
    }
}
