using System.Runtime.CompilerServices;

namespace Matek.Core.Spatial;

/// <summary>
/// Grid hash spasial 2D di bidang tanah XZ tanpa alokasi GC di hot loop untuk query tetangga cepat.
/// </summary>
public sealed class SpatialHashGrid
{
    private readonly float _inverseCellSize;
    private readonly Dictionary<long, List<int>> _cells;
    private readonly List<List<int>> _usedBuckets;
    private readonly Stack<List<int>> _bucketPool;

    public float CellSize { get; }

    public SpatialHashGrid(float cellSize = 4.0f, int initialBucketCapacity = 128)
    {
        if ( cellSize <= 0f )
        {
            throw new ArgumentOutOfRangeException(nameof(cellSize), "Cell size must be positive.");
        }

        CellSize = cellSize;
        _inverseCellSize = 1.0f / cellSize;
        _cells = new Dictionary<long, List<int>>(initialBucketCapacity);
        _usedBuckets = new List<List<int>>(initialBucketCapacity);
        _bucketPool = new Stack<List<int>>(initialBucketCapacity);

        // Pre-alokasi bucket di awal agar Insert() tidak memicu alokasi berulang
        for ( int bucketIndex = 0; bucketIndex < initialBucketCapacity; bucketIndex++ )
        {
            _bucketPool.Push(new List<int>(8));
        }
    }

    public void Clear()
    {
        // Kembalikan list bucket ke pool tanpa melepas memorinya (zero-GC)
        for ( int bucketIndex = 0; bucketIndex < _usedBuckets.Count; bucketIndex++ )
        {
            var bucket = _usedBuckets[bucketIndex];
            bucket.Clear();
            _bucketPool.Push(bucket);
        }

        _usedBuckets.Clear();
        _cells.Clear();
    }

    public void Insert(int entityIndex, float worldX, float worldZ)
    {
        int cellX = FastFloor(worldX * _inverseCellSize);
        int cellZ = FastFloor(worldZ * _inverseCellSize);
        long cellKey = PackKey(cellX, cellZ);

        if ( !_cells.TryGetValue(cellKey, out var bucket) )
        {
            bucket = _bucketPool.Count > 0 ? _bucketPool.Pop() : new List<int>(8);
            _cells.Add(cellKey, bucket);
            _usedBuckets.Add(bucket);
        }

        bucket.Add(entityIndex);
    }

    /// <summary>
    /// Mengambil kandidat indeks entitas di sel yang beririsan dengan area lingkaran XZ.
    /// Memakai ulang buffer <paramref name="queryResults"/> dari pemanggil agar bebas alokasi.
    /// </summary>
    public void QueryAABB(float centerX, float centerZ, float radius, List<int> queryResults)
    {
        queryResults.Clear();

        int minCellX = FastFloor(( centerX - radius ) * _inverseCellSize);
        int maxCellX = FastFloor(( centerX + radius ) * _inverseCellSize);
        int minCellZ = FastFloor(( centerZ - radius ) * _inverseCellSize);
        int maxCellZ = FastFloor(( centerZ + radius ) * _inverseCellSize);

        for ( int cellZ = minCellZ; cellZ <= maxCellZ; cellZ++ )
        {
            for ( int cellX = minCellX; cellX <= maxCellX; cellX++ )
            {
                if ( _cells.TryGetValue(PackKey(cellX, cellZ), out var bucket) )
                {
                    for ( int itemIndex = 0; itemIndex < bucket.Count; itemIndex++ )
                    {
                        queryResults.Add(bucket[itemIndex]);
                    }
                }
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int FastFloor(float value) => ( int )MathF.Floor(value);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static long PackKey(int cellX, int cellZ) => ( ( long )cellX << 32 ) | ( uint )cellZ;
}
