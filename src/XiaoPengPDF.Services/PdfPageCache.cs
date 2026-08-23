using XiaoPengPDF.Core.Models;

namespace XiaoPengPDF.Services;

/// <summary>
/// 页面渲染位图的线程安全 LRU 缓存，避免重复渲染与翻页白屏。
/// </summary>
public class PdfPageCache
{
    public readonly record struct PageCacheKey(int PageIndex, int Width, int Height, int Rotation);

    private sealed record CacheEntry(PageCacheKey Key, RenderedPageImage Image);

    private readonly int _maxCapacity;
    private readonly object _lock = new();
    private readonly Dictionary<PageCacheKey, LinkedListNode<CacheEntry>> _map;
    private readonly LinkedList<CacheEntry> _list;

    public int MaxCapacity => _maxCapacity;

    public int Count
    {
        get
        {
            lock (_lock)
            {
                return _map.Count;
            }
        }
    }

    public PdfPageCache(int maxCapacity = 30)
    {
        if (maxCapacity <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxCapacity), "Capacity must be positive.");

        _maxCapacity = maxCapacity;
        _map = new Dictionary<PageCacheKey, LinkedListNode<CacheEntry>>(maxCapacity);
        _list = new LinkedList<CacheEntry>();
    }

    /// <summary>
    /// 尝试从缓存中获取已渲染的图像。
    /// </summary>
    public bool TryGet(int pageIndex, int width, int height, int rotation, out RenderedPageImage? image)
    {
        var key = new PageCacheKey(pageIndex, width, height, rotation);
        lock (_lock)
        {
            if (_map.TryGetValue(key, out var node))
            {
                // 移动到头部（标记为最近使用）
                _list.Remove(node);
                _list.AddFirst(node);
                image = node.Value.Image;
                return true;
            }
        }

        image = null;
        return false;
    }

    /// <summary>
    /// 将渲染好的图像放入缓存。若超出容量则淘汰最久未使用（LRU）的页面。
    /// </summary>
    public void Add(int pageIndex, int width, int height, int rotation, RenderedPageImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        var key = new PageCacheKey(pageIndex, width, height, rotation);

        lock (_lock)
        {
            if (_map.TryGetValue(key, out var existingNode))
            {
                _list.Remove(existingNode);
                _list.AddFirst(existingNode);
                return;
            }

            if (_map.Count >= _maxCapacity)
            {
                var lru = _list.Last;
                if (lru != null)
                {
                    _list.RemoveLast();
                    _map.Remove(lru.Value.Key);
                }
            }

            var entry = new CacheEntry(key, image);
            var newNode = _list.AddFirst(entry);
            _map[key] = newNode;
        }
    }

    /// <summary>
    /// 清空所有缓存数据。
    /// </summary>
    public void Clear()
    {
        lock (_lock)
        {
            _map.Clear();
            _list.Clear();
        }
    }
}
