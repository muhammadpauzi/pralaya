// Untuk atribut [MethodImpl] di bawah.
using System.Runtime.CompilerServices;

namespace Pralaya.Core.Spatial;

/**
 * Grid pencari tetangga cepat di bidang tanah (X dan Z) yang tidak memesan memori baru
 * saat game berjalan setiap frame.
 *
 * Cara kerjanya: dunia dibagi menjadi petak-petak persegi berukuran CellSize. Setiap karakter
 * dimasukkan ke wadah (bucket) milik petaknya. Saat mencari tetangga di sekitar suatu titik,
 * kita cukup memeriksa petak di dekat titik itu saja, bukan memeriksa semua karakter di dunia.
 * Wadah yang sudah dipakai didaur ulang lewat tumpukan (pool) agar kinerja game tetap mulus.
 *
 * Kenapa dipisah:
 * Dipisah ke namespace Spatial tersendiri dan hanya menyimpan angka indeks (bukan objek SimEntity)
 * supaya kelas ini bersifat umum dan bisa dipakai ulang untuk entitas, peti, atau objek lain.
 *
 * Konteks:
 * Dimiliki oleh SimulationWorld.SpatialGrid. Setiap langkah simulasi di SimulationWorld.Update(),
 * grid dikosongkan lewat Clear(), diisi ulang dengan Insert() untuk semua entitas hidup, lalu
 * ditanya lewat QueryAABB() di SimulationWorld.ResolveCollisions().
 *
 * Contoh:
 * Dengan CellSize = 4.0f, entitas di (5.2, -1.3) masuk ke sel (1, -1). QueryAABB(5.0f, 0.0f, 1.25f, results)
 * hanya memeriksa sel-sel yang bersinggungan dengan kotak [3.75..6.25, -1.25..1.25].
 */
public sealed class SpatialHashGrid
{
    // Nilai 1 / CellSize disimpan sekali di awal karena perkalian lebih cepat daripada pembagian.
    private readonly float _inverseCellSize;
    // Peta yang menghubungkan kode petak (gabungan X dan Z) ke daftar nomor urut karakter di dalamnya.
    private readonly Dictionary<long, List<int>> _cells;
    // Daftar wadah yang sedang terpakai langkah ini, agar mudah dikembalikan ke pool saat dibersihkan.
    private readonly List<List<int>> _usedBuckets;
    // Tumpukan wadah kosong yang siap dipakai ulang.
    private readonly Stack<List<int>> _bucketPool;

    // Ukuran panjang sisi satu petak grid dalam meter.
    public float CellSize { get; }

    /**
     * Membuat grid baru dan menyiapkan wadah cadangan di awal.
     * - cellSize: ukuran satu petak (sebaiknya ~2x jarak pencarian terbesar, bawaan 4 meter).
     * - initialBucketCapacity: jumlah wadah yang dipesan di awal agar tidak perlu alokasi saat game berjalan.
     * Akan melempar error jika cellSize bernilai nol atau negatif.
     */
    public SpatialHashGrid(float cellSize = 4.0f, int initialBucketCapacity = 128)
    {
        // Cegah ukuran nol atau negatif karena 1 / cellSize akan menjadi tak hingga atau salah.
        if ( cellSize <= 0f )
        {
            // nameof(cellSize) otomatis menghasilkan nama parameter yang aman jika nanti diubah.
            throw new ArgumentOutOfRangeException(nameof(cellSize), "Cell size must be positive.");
        }

        CellSize = cellSize;
        _inverseCellSize = 1.0f / cellSize;
        // Kapasitas awal disiapkan supaya daftar tidak perlu memperbesar memorinya saat game berjalan.
        _cells = new Dictionary<long, List<int>>(initialBucketCapacity);
        _usedBuckets = new List<List<int>>(initialBucketCapacity);
        _bucketPool = new Stack<List<int>>(initialBucketCapacity);

        /**
         * Siapkan wadah kosong sejak awal agar fungsi Insert() tidak perlu memesan memori baru.
         * Kapasitas awal 8 karakter per wadah sudah cukup untuk kepadatan normal satu petak.
         */
        for ( var bucketIndex = 0; bucketIndex < initialBucketCapacity; bucketIndex++ )
        {
            _bucketPool.Push(new List<int>(8));
        }
    }

    /**
     * Mengosongkan isi grid untuk dipakai ulang pada langkah berikutnya tanpa membuang memorinya.
     */
    public void Clear()
    {
        /**
         * Kembalikan semua wadah yang terpakai ke pool. Memanggil Clear() pada List hanya mereset
         * jumlah isinya ke nol tanpa melepas memori internalnya, jadi bisa langsung dipakai lagi.
         */
        for ( var bucketIndex = 0; bucketIndex < _usedBuckets.Count; bucketIndex++ )
        {
            var bucket = _usedBuckets[bucketIndex];
            bucket.Clear();
            _bucketPool.Push(bucket);
        }

        _usedBuckets.Clear();
        // Dictionary.Clear() juga tetap mempertahankan kapasitas memori yang sudah disiapkan.
        _cells.Clear();
    }

    /**
     * Memasukkan nomor urut karakter ke dalam petak yang sesuai dengan posisinya (worldX, worldZ).
     */
    public void Insert(int entityIndex, float worldX, float worldZ)
    {
        // Ubah meter menjadi nomor petak, dibulatkan ke bawah agar posisi negatif (misal -0.5) masuk petak -1.
        var cellX = FastFloor(worldX * _inverseCellSize);
        var cellZ = FastFloor(worldZ * _inverseCellSize);
        var cellKey = PackKey(cellX, cellZ);

        // Cek apakah petak ini sudah punya wadah; jika belum, ambil dari pool.
        if ( !_cells.TryGetValue(cellKey, out var bucket) )
        {
            // Ambil wadah kosong dari pool; hanya buat baru jika stok di pool benar-benar habis.
            bucket = _bucketPool.Count > 0 ? _bucketPool.Pop() : new List<int>(8);
            _cells.Add(cellKey, bucket);
            // Catat agar nanti dikembalikan lagi ke pool saat Clear() dipanggil.
            _usedBuckets.Add(bucket);
        }

        bucket.Add(entityIndex);
    }

    /**
     * Mengumpulkan daftar kandidat nomor urut karakter di sekitar titik (centerX, centerZ)
     * dalam kotak pencarian selebar radius, lalu menyimpannya ke dalam daftar queryResults.
     *
     * Parameter queryResults dikirim oleh pemanggil (bukan dibuat baru di sini) agar pemanggil
     * bisa memakai ulang satu List<int> berkali-kali tiap frame tanpa membebani memori.
     * Hasilnya masih berupa kandidat dalam area kotak, jadi pemanggil tetap perlu mengecek
     * jarak lingkaran yang tepat jika membutuhkannya.
     */
    public void QueryAABB(float centerX, float centerZ, float radius, List<int> queryResults)
    {
        queryResults.Clear();

        // Hitung batas petak paling kiri/kanan dan atas/bawah yang tersentuh kotak pencarian.
        var minCellX = FastFloor(( centerX - radius ) * _inverseCellSize);
        var maxCellX = FastFloor(( centerX + radius ) * _inverseCellSize);
        var minCellZ = FastFloor(( centerZ - radius ) * _inverseCellSize);
        var maxCellZ = FastFloor(( centerZ + radius ) * _inverseCellSize);

        // Periksa semua petak di dalam rentang batas tersebut (batas akhir ikut diperiksa dengan <=).
        for ( var cellZ = minCellZ; cellZ <= maxCellZ; cellZ++ )
        {
            for ( var cellX = minCellX; cellX <= maxCellX; cellX++ )
            {
                // Jika petak tidak ada di kamus berarti petaknya kosong, jadi langsung dilewati.
                if ( _cells.TryGetValue(PackKey(cellX, cellZ), out var bucket) )
                {
                    // Salin semua nomor urut karakter di wadah ini ke daftar hasil.
                    for ( var itemIndex = 0; itemIndex < bucket.Count; itemIndex++ )
                    {
                        queryResults.Add(bucket[itemIndex]);
                    }
                }
            }
        }
    }

    /**
     * Membulatkan angka desimal ke bawah (ke arah minus tak hingga) lalu mengubahnya ke bilangan bulat.
     * Pembulatan biasa dengan (int) salah untuk angka negatif (misal -0.5 menjadi 0, padahal harusnya -1).
     */
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int FastFloor(float value) => ( int )MathF.Floor(value);

    /**
     * Menggabungkan dua angka koordinat 32-bit (cellX dan cellZ) menjadi satu kode kunci 64-bit.
     * cellZ diubah ke uint dulu agar tanda negatifnya tidak merusak bagian cellX saat digabungkan.
     */
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static long PackKey(int cellX, int cellZ) => ( ( long )cellX << 32 ) | ( uint )cellZ;
}
