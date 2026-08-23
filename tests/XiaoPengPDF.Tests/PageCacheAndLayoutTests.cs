using XiaoPengPDF.Core.Enums;
using XiaoPengPDF.Core.Models;
using XiaoPengPDF.Infrastructure.Configuration;
using XiaoPengPDF.Services;
using Xunit;

namespace XiaoPengPDF.Tests;

public class PdfPageCacheTests
{
    private static RenderedPageImage CreateDummyImage(int width = 100, int height = 100)
    {
        return new RenderedPageImage
        {
            Width = width,
            Height = height,
            Pixels = new byte[width * height * 4]
        };
    }

    [Fact]
    public void Cache_AddAndRetrieve_Success()
    {
        var cache = new PdfPageCache(maxCapacity: 5);
        var image = CreateDummyImage(200, 300);

        cache.Add(pageIndex: 0, width: 200, height: 300, rotation: 0, image);

        bool found = cache.TryGet(pageIndex: 0, width: 200, height: 300, rotation: 0, out var retrieved);
        Assert.True(found);
        Assert.NotNull(retrieved);
        Assert.Equal(200, retrieved!.Width);
        Assert.Equal(300, retrieved.Height);
        Assert.Equal(1, cache.Count);
    }

    [Fact]
    public void Cache_MissOnDifferentDimensionOrRotation()
    {
        var cache = new PdfPageCache(maxCapacity: 5);
        var image = CreateDummyImage(200, 300);

        cache.Add(pageIndex: 0, width: 200, height: 300, rotation: 0, image);

        bool foundDifferentSize = cache.TryGet(pageIndex: 0, width: 400, height: 600, rotation: 0, out var retrievedSize);
        Assert.False(foundDifferentSize);
        Assert.Null(retrievedSize);

        bool foundDifferentRotation = cache.TryGet(pageIndex: 0, width: 200, height: 300, rotation: 90, out var retrievedRot);
        Assert.False(foundDifferentRotation);
        Assert.Null(retrievedRot);
    }

    [Fact]
    public void Cache_EvictsLru_WhenCapacityExceeded()
    {
        var cache = new PdfPageCache(maxCapacity: 3);

        cache.Add(0, 100, 100, 0, CreateDummyImage());
        cache.Add(1, 100, 100, 0, CreateDummyImage());
        cache.Add(2, 100, 100, 0, CreateDummyImage());

        Assert.Equal(3, cache.Count);

        // 访问第 0 页，使其成为最近使用（MRU），此时第 1 页为最久未使用（LRU）
        cache.TryGet(0, 100, 100, 0, out _);

        // 插入第 3 页，超出容量 3，应淘汰第 1 页
        cache.Add(3, 100, 100, 0, CreateDummyImage());

        Assert.Equal(3, cache.Count);
        Assert.True(cache.TryGet(0, 100, 100, 0, out _)); // 第 0 页仍保留
        Assert.False(cache.TryGet(1, 100, 100, 0, out _)); // 第 1 页被淘汰
        Assert.True(cache.TryGet(2, 100, 100, 0, out _)); // 第 2 页保留
        Assert.True(cache.TryGet(3, 100, 100, 0, out _)); // 第 3 页保留
    }

    [Fact]
    public void Cache_Clear_EmptiesAllEntries()
    {
        var cache = new PdfPageCache(maxCapacity: 5);
        cache.Add(0, 100, 100, 0, CreateDummyImage());
        cache.Add(1, 100, 100, 0, CreateDummyImage());

        Assert.Equal(2, cache.Count);
        cache.Clear();
        Assert.Equal(0, cache.Count);
        Assert.False(cache.TryGet(0, 100, 100, 0, out _));
    }
}

public class LayoutModeSettingsTests
{
    [Fact]
    public void AppSettings_DefaultScrollMode_RoundTrip()
    {
        var original = new AppSettings
        {
            DefaultScrollMode = "Book"
        };

        var json = System.Text.Json.JsonSerializer.Serialize(original);
        var restored = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(json);

        Assert.NotNull(restored);
        Assert.Equal("Book", restored!.DefaultScrollMode);
    }

    [Fact]
    public void PdfScrollMode_EnumValues_AreExpected()
    {
        Assert.True(Enum.IsDefined(typeof(PdfScrollMode), PdfScrollMode.SinglePage));
        Assert.True(Enum.IsDefined(typeof(PdfScrollMode), PdfScrollMode.Continuous));
        Assert.True(Enum.IsDefined(typeof(PdfScrollMode), PdfScrollMode.TwoPage));
        Assert.True(Enum.IsDefined(typeof(PdfScrollMode), PdfScrollMode.TwoPageContinuous));
        Assert.True(Enum.IsDefined(typeof(PdfScrollMode), PdfScrollMode.Book));
        Assert.True(Enum.IsDefined(typeof(PdfScrollMode), PdfScrollMode.HorizontalContinuous));
    }

    [Fact]
    public void PdfPageColorMode_EnumValues_AreExpected()
    {
        Assert.True(Enum.IsDefined(typeof(PdfPageColorMode), PdfPageColorMode.Default));
        Assert.True(Enum.IsDefined(typeof(PdfPageColorMode), PdfPageColorMode.Sepia));
        Assert.True(Enum.IsDefined(typeof(PdfPageColorMode), PdfPageColorMode.Green));
        Assert.True(Enum.IsDefined(typeof(PdfPageColorMode), PdfPageColorMode.Night));
    }
}
