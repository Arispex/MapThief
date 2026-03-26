namespace MapThief.Protocol;

using MapThief.World;

/// <summary>
/// 跟踪哪些 tile section 已经从服务器接收完成。
/// </summary>
public class SectionTracker
{
    private readonly bool[,] _received;
    private int _receivedCount;
    private readonly int _totalSections;
    private readonly int _maxSectionsX;
    private readonly int _maxSectionsY;

    public SectionTracker(WorldInfo worldInfo)
    {
        _maxSectionsX = worldInfo.MaxSectionsX;
        _maxSectionsY = worldInfo.MaxSectionsY;
        _totalSections = worldInfo.TotalSections;
        _received = new bool[_maxSectionsX, _maxSectionsY];
    }

    public int ReceivedCount => _receivedCount;
    public int TotalSections => _totalSections;
    public bool AllReceived => _receivedCount >= _totalSections;

    /// <summary>
    /// 标记 tile section 已接收（通过 tile 坐标计算 section 坐标）。
    /// </summary>
    public void MarkReceived(int tileX, int tileY, int width, int height)
    {
        int sxStart = tileX / WorldInfo.SectionWidth;
        int syStart = tileY / WorldInfo.SectionHeight;
        int sxEnd = (tileX + width - 1) / WorldInfo.SectionWidth;
        int syEnd = (tileY + height - 1) / WorldInfo.SectionHeight;

        for (int sx = sxStart; sx <= sxEnd && sx < _maxSectionsX; sx++)
        {
            for (int sy = syStart; sy <= syEnd && sy < _maxSectionsY; sy++)
            {
                if (!_received[sx, sy])
                {
                    _received[sx, sy] = true;
                    _receivedCount++;
                }
            }
        }
    }

    public bool IsSectionReceived(int sectionX, int sectionY)
        => _received[sectionX, sectionY];

    /// <summary>
    /// 获取所有未接收的 section，返回其 tile 中心坐标。
    /// </summary>
    public IEnumerable<(int tileX, int tileY)> GetMissingSectionCenters()
    {
        for (int sx = 0; sx < _maxSectionsX; sx++)
            for (int sy = 0; sy < _maxSectionsY; sy++)
                if (!_received[sx, sy])
                    yield return (sx * WorldInfo.SectionWidth + WorldInfo.SectionWidth / 2,
                                  sy * WorldInfo.SectionHeight + WorldInfo.SectionHeight / 2);
    }
}
