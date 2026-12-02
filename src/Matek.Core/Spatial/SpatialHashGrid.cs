// Untuk atribut [MethodImpl] di bawah.
using System.Runtime.CompilerServices;

namespace Matek.Core.Spatial;

/// <summary>
/// Grid hash spasial 2D di bidang tanah XZ tanpa alokasi GC di hot loop untuk query tetangga cepat.
/// </summary>
/// <remarks>
/// Ide dasarnya: dunia dibagi menjadi sel persegi berukuran <see cref="CellSize"/>.
/// Tiap entitas dimasukkan ke "bucket" (List indeks) milik selnya. Untuk mencari tetangga,
/// cukup periksa sel di sekitar titik, bukan semua entitas. Biaya turun dari O(n²) menjadi
/// kira-kira O(n) bila entitas tersebar.
/// <para>
/// Disebut "hash" karena hanya sel yang berisi yang disimpan di Dictionary, sehingga dunia
/// bisa tak terbatas tanpa array raksasa. Grid dibangun ulang tiap tick (Clear lalu Insert),
/// dan List bucket didaur ulang lewat pool supaya Garbage Collector tidak pernah terpicu.
/// </para>
/// </remarks>
public sealed class SpatialHashGrid
{
    // 1 / CellSize disimpan sekali: perkalian jauh lebih murah daripada pembagian di hot loop.
    private readonly float _inverseCellSize;
    // Peta kunci sel (X dan Z dikemas jadi satu long) ke bucket berisi indeks entitas.
    private readonly Dictionary<long, List<int>> _cells;
    // Daftar bucket yang sedang dipakai tick ini, agar Clear() bisa mengembalikannya ke pool.
    private readonly List<List<int>> _usedBuckets;
    // Pool bucket kosong siap pakai (object pooling). Stack: Push/Pop O(1).
    private readonly Stack<List<int>> _bucketPool;

    // Ukuran sisi sel dalam meter.
    public float CellSize { get; }

    /// <summary>
    /// Membuat grid dan mengisi pool bucket di awal.
    /// </summary>
    /// <param name="cellSize">
    /// Sisi sel dalam meter. Idealnya sekitar 2x radius query terbesar; default 4 m.
    /// </param>
    /// <param name="initialBucketCapacity">Jumlah bucket yang dialokasikan di awal (default 128).</param>
    /// <exception cref="ArgumentOutOfRangeException">Bila <paramref name="cellSize"/> &lt;= 0.</exception>
    public SpatialHashGrid(float cellSize = 4.0f, int initialBucketCapacity = 128)
    {
        // Validasi input: ukuran nol akan membuat 1 / cellSize tak hingga.
        if ( cellSize <= 0f )
        {
            // nameof(cellSize) menghasilkan string "cellSize" yang ikut berubah bila parameter di-rename.
            throw new ArgumentOutOfRangeException(nameof(cellSize), "Cell size must be positive.");
        }

        CellSize = cellSize;
        _inverseCellSize = 1.0f / cellSize;
        // Kapasitas awal mencegah koleksi tumbuh (dan realokasi) saat runtime.
        _cells = new Dictionary<long, List<int>>(initialBucketCapacity);
        _usedBuckets = new List<List<int>>(initialBucketCapacity);
        _bucketPool = new Stack<List<int>>(initialBucketCapacity);

        // Pre-alokasi bucket di awal agar Insert() tidak memicu alokasi berulang.
        // Tiap bucket berkapasitas 8 entitas, cukup untuk kepadatan normal satu sel.
        for ( int bucketIndex = 0; bucketIndex < initialBucketCapacity; bucketIndex++ )
        {
            _bucketPool.Push(new List<int>(8));
        }
    }

    /// <summary>
    /// Mengosongkan grid untuk dibangun ulang, tanpa membuang memori bucket.
    /// </summary>
    public void Clear()
    {
        // Kembalikan list bucket ke pool tanpa melepas memorinya (zero-GC).
        // List.Clear() hanya mereset Count ke 0; array internalnya tetap ada untuk dipakai ulang.
        for ( int bucketIndex = 0; bucketIndex < _usedBuckets.Count; bucketIndex++ )
        {
            var bucket = _usedBuckets[bucketIndex];
            bucket.Clear();
            _bucketPool.Push(bucket);
        }

        _usedBuckets.Clear();
        // Dictionary.Clear() juga mempertahankan kapasitas internalnya.
        _cells.Clear();
    }

    /// <summary>
    /// Memasukkan indeks entitas ke sel yang memuat posisi (worldX, worldZ).
    /// </summary>
    /// <param name="entityIndex">Indeks entitas di list milik pemanggil (bukan Id).</param>
    /// <param name="worldX">Posisi X dalam meter.</param>
    /// <param name="worldZ">Posisi Z dalam meter.</param>
    public void Insert(int entityIndex, float worldX, float worldZ)
    {
        // Ubah meter ke koordinat sel. Floor (bukan cast biasa) agar -0.5 masuk sel -1, bukan sel 0.
        int cellX = FastFloor(worldX * _inverseCellSize);
        int cellZ = FastFloor(worldZ * _inverseCellSize);
        long cellKey = PackKey(cellX, cellZ);

        // TryGetValue: satu kali lookup untuk cek ada sekaligus ambil nilainya.
        if ( !_cells.TryGetValue(cellKey, out var bucket) )
        {
            // Sel baru: ambil bucket dari pool; alokasi baru hanya bila pool habis (jarang).
            bucket = _bucketPool.Count > 0 ? _bucketPool.Pop() : new List<int>(8);
            _cells.Add(cellKey, bucket);
            // Catat agar dikembalikan ke pool saat Clear().
            _usedBuckets.Add(bucket);
        }

        bucket.Add(entityIndex);
    }

    /// <summary>
    /// Mengambil kandidat indeks entitas di sel yang beririsan dengan area lingkaran XZ.
    /// Memakai ulang buffer <paramref name="queryResults"/> dari pemanggil agar bebas alokasi.
    /// </summary>
    /// <param name="centerX">Pusat area X dalam meter.</param>
    /// <param name="centerZ">Pusat area Z dalam meter.</param>
    /// <param name="radius">Radius pencarian dalam meter.</param>
    /// <param name="queryResults">Buffer hasil; dikosongkan dulu lalu diisi.</param>
    /// <remarks>
    /// Area yang diperiksa adalah kotak pembungkus lingkaran (AABB, Axis-Aligned Bounding Box),
    /// jadi hasilnya hanya KANDIDAT: pemanggil masih perlu cek jarak sebenarnya
    /// bila butuh lingkaran yang tepat.
    /// </remarks>
    public void QueryAABB(float centerX, float centerZ, float radius, List<int> queryResults)
    {
        queryResults.Clear();

        // Rentang sel yang disentuh kotak [center - radius, center + radius] di tiap sumbu.
        int minCellX = FastFloor(( centerX - radius ) * _inverseCellSize);
        int maxCellX = FastFloor(( centerX + radius ) * _inverseCellSize);
        int minCellZ = FastFloor(( centerZ - radius ) * _inverseCellSize);
        int maxCellZ = FastFloor(( centerZ + radius ) * _inverseCellSize);

        // Telusuri semua sel di rentang tersebut (batas atas inklusif, makanya <=).
        for ( int cellZ = minCellZ; cellZ <= maxCellZ; cellZ++ )
        {
            for ( int cellX = minCellX; cellX <= maxCellX; cellX++ )
            {
                // Sel yang tidak ada di Dictionary berarti kosong; dilewati.
                if ( _cells.TryGetValue(PackKey(cellX, cellZ), out var bucket) )
                {
                    // Salin semua indeks entitas di bucket ke hasil (loop for: tanpa alokasi enumerator).
                    for ( int itemIndex = 0; itemIndex < bucket.Count; itemIndex++ )
                    {
                        queryResults.Add(bucket[itemIndex]);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Membulatkan ke bawah (menuju minus tak hingga) lalu mengubah ke int.
    /// </summary>
    /// <remarks>
    /// Cast <c>(int)</c> saja memotong menuju nol (-0.5 jadi 0), salah untuk koordinat negatif.
    /// AggressiveInlining meminta JIT menyalin isi fungsi kecil ini ke pemanggil (tanpa overhead panggilan).
    /// </remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int FastFloor(float value) => ( int )MathF.Floor(value);

    /// <summary>
    /// Mengemas dua int 32-bit menjadi satu kunci long 64-bit: X di 32 bit atas, Z di 32 bit bawah.
    /// </summary>
    /// <remarks>
    /// Kunci long lebih cepat di-hash daripada tuple/struct. Z di-cast ke <c>uint</c> dulu agar
    /// bilangan negatif tidak di-sign-extend (bit 1 di bagian atas) dan merusak bagian X saat di-OR.
    /// </remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static long PackKey(int cellX, int cellZ) => ( ( long )cellX << 32 ) | ( uint )cellZ;
}
