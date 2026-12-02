using System.Numerics;
using Matek.Core.Entities;
using Matek.Core.Spatial;
using Matek.Core.World;

namespace Matek.Core.Simulation;

/**
 * Dunia simulasi yang terpisah sepenuhnya dari proses menggambar MonoGame,
 * dan berhenti bersih saat game sedang di-pause.
 *
 * Kelas ini hanya mengurus logika (posisi, gerak, animasi) tanpa menyentuh kartu grafis
 * atau pembacaan tombol langsung. Game loop di Matek.Engine memanggil Update(), lalu
 * bagian gambar membaca hasilnya. Dengan begitu logika game bisa diuji otomatis tanpa layar,
 * dan fitur pause cukup menghentikan pemanggilan logika ini.
 */
public sealed class SimulationWorld
{
    // Daftar semua karakter; diberi kapasitas awal 64 agar tidak perlu memperbesar memori di awal.
    private readonly List<SimEntity> _entities = new(64);
    // Penghitung ID berikutnya; mulai dari 1 agar angka 0 bisa dianggap "kosong".
    private int _nextEntityId = 1;

    // Grid pencari tetangga cepat: ukuran kotak 4 meter dengan 128 wadah siap pakai.
    public SpatialHashGrid SpatialGrid { get; } = new(cellSize: 4.0f, initialBucketCapacity: 128);
    // Petak tanah pertama di koordinat (0, 0), mencakup area 0 sampai 32 meter.
    public TerrainChunkData StartingChunk { get; } = new(0, 0);

    /**
     * Jumlah chunk dari pusat ke tepi world. Radius 2 = grid 5x5 chunk (chunk -2..2 di X dan Z),
     * sehingga luas world 5 x 32m = 160m x 160m dengan chunk (0, 0) di tengah.
     */
    public const int WorldRadiusChunks = 2;

    // Batas world dalam meter: chunk -2 mulai di -64m, chunk 2 berakhir di 3 x 32 = 96m.
    public const float WorldMinMeters = -WorldRadiusChunks * TerrainConstants.ChunkSizeMeters;
    public const float WorldMaxMeters = ( WorldRadiusChunks + 1 ) * TerrainConstants.ChunkSizeMeters;

    // Semua chunk world (termasuk StartingChunk); dibuat sekali di constructor, tidak berubah saat main.
    public IReadOnlyList<TerrainChunkData> Chunks => _chunks;
    private readonly List<TerrainChunkData> _chunks = new(( ( WorldRadiusChunks * 2 ) + 1 ) * ( ( WorldRadiusChunks * 2 ) + 1 ));
    // Daftar bangunan modular seperti dinding dan pintu.
    public ModularGrid Architecture { get; } = new();

    // Daftar karakter yang hanya boleh dibaca dari luar (untuk digambar atau ditampilkan di UI).
    public IReadOnlyList<SimEntity> Entities => _entities;
    // Simpan referensi langsung ke pemain agar tidak perlu mencarinya berulang kali tiap frame.
    public SimEntity Player { get; }

    // Total waktu simulasi berjalan (detik); tidak ikut bertambah saat game di-pause.
    public float ElapsedSimulationSeconds { get; private set; }
    // Kecepatan jalan/lari pemain dalam meter per detik (3.4 = batas mulai berlari).
    public float PlayerMoveSpeed { get; set; } = 3.4f;

    /**
     * Menyiapkan dunia awal: kolam air, contoh dinding dengan pintu, dan karakter pemain.
     */
    public SimulationWorld()
    {
        // Ukir cekungan air awal di petak 32x32m: pusatnya di titik (22, 20) dengan jari-jari 4 meter.
        StartingChunk.CarveWaterBasin(centerX: 22, centerZ: 20, radiusMeters: 4.0f);

        // Susun grid chunk world baris demi baris; chunk (0, 0) memakai StartingChunk yang sudah ada kolamnya.
        for ( int chunkZ = -WorldRadiusChunks; chunkZ <= WorldRadiusChunks; chunkZ++ )
        {
            for ( int chunkX = -WorldRadiusChunks; chunkX <= WorldRadiusChunks; chunkX++ )
            {
                _chunks.Add(chunkX == 0 && chunkZ == 0 ? StartingChunk : new TerrainChunkData(chunkX, chunkZ));
            }
        }

        /**
         * Pasang contoh dinding modular selebar 1 meter dan sebuah pintu berengsel.
         * Tiga kotak berderet di Z = 8: dinding, kusen pintu, lalu dinding lagi.
         */
        Architecture.AddPiece(8, 8, ModularPieceKind.WallSolid, CardinalDirection.North);
        Architecture.AddPiece(9, 8, ModularPieceKind.WallDoorFrame, CardinalDirection.North);
        Architecture.AddPiece(10, 8, ModularPieceKind.WallSolid, CardinalDirection.North);

        // Munculkan pemain di posisi (12, 0, 12) meter dengan tampilan penyintas bawaan.
        Player = SpawnEntity(EntityKind.Player, new Vector3(12f, 0f, 12f), CharacterAppearance.DefaultSurvivor());
    }

    /**
     * Membuat karakter baru dengan ID unik dan memasukkannya ke dunia game.
     * Panggil fungsi ini hanya saat memunculkan karakter, bukan di setiap frame.
     */
    public SimEntity SpawnEntity(EntityKind kind, Vector3 position, CharacterAppearance appearance)
    {
        // Memakai nilai ID saat ini lalu langsung menaikkan angkanya untuk entitas berikutnya.
        var entity = new SimEntity(_nextEntityId++, kind, position, appearance);
        _entities.Add(entity);
        return entity;
    }

    /**
     * Memajukan simulasi sebesar elapsedSeconds detik; tidak melakukan apa pun jika isPaused bernilai true.
     * Input gerak pemain sudah disesuaikan dengan arah kamera isometrik oleh pemanggil.
     * Fungsi ini berjalan setiap frame sehingga tidak boleh memesan memori baru.
     */
    public void Update(float elapsedSeconds, Vector2 playerMoveInput, bool isPaused)
    {
        // Berhenti langsung jika game sedang pause atau waktu berlalu tidak valid (nol/negatif).
        if ( isPaused || elapsedSeconds <= 0f )
        {
            return;
        }

        ElapsedSimulationSeconds += elapsedSeconds;

        /**
         * 1. Perbarui gerak pemain berdasarkan input arah.
         * LengthSquared lebih ringan daripada Length karena tanpa akar kuadrat.
         * Ambang 0.001 menyaring getaran kecil stik analog dan mencegah pembagian nol.
         */
        if ( playerMoveInput.LengthSquared() > 0.001f )
        {
            // Ubah panjang vektor menjadi 1 agar gerak diagonal tidak lebih cepat dari gerak lurus.
            Vector2 moveDirection = Vector2.Normalize(playerMoveInput);
            // Petakan input 2D ke bidang tanah 3D: Y input menjadi sumbu Z dunia, tinggi Y tetap 0.
            Player.Forward = new Vector3(moveDirection.X, 0f, moveDirection.Y);
            Player.Velocity = new Vector3(moveDirection.X * PlayerMoveSpeed, 0f, moveDirection.Y * PlayerMoveSpeed);
            /**
             * Posisi baru = posisi lama + (kecepatan * waktu). Mengalikan dengan elapsedSeconds
             * membuat kecepatan jalan tetap sama baik di layar 30 fps maupun 144 fps.
             */
            Player.Position += Player.Velocity * elapsedSeconds;

            // Jaga pemain tetap di dalam world: jepit X dan Z ke batas world dikurangi radius tubuhnya.
            Player.Position = new Vector3(
                Math.Clamp(Player.Position.X, WorldMinMeters + Player.Radius, WorldMaxMeters - Player.Radius),
                Player.Position.Y,
                Math.Clamp(Player.Position.Z, WorldMinMeters + Player.Radius, WorldMaxMeters - Player.Radius)
            );
        }
        else
        {
            // Tanpa input: berhenti bergerak, tetapi arah hadap terakhir tetap dipertahankan.
            Player.Velocity = Vector3.Zero;
        }

        /**
         * 2. Isi ulang grid pencari tetangga tanpa memesan memori baru.
         * Dibangun ulang tiap langkah karena caranya sederhana dan sangat cepat.
         */
        SpatialGrid.Clear();
        for ( int entityIndex = 0; entityIndex < _entities.Count; entityIndex++ )
        {
            SimEntity entity = _entities[entityIndex];
            // Karakter yang sudah mati tidak dimasukkan agar tidak ikut terdeteksi saat mencari tetangga.
            if ( entity.IsAlive )
            {
                // Simpan nomor urut di daftar saja (bukan objeknya) agar tetap ringan.
                SpatialGrid.Insert(entityIndex, entity.Position.X, entity.Position.Z);
            }
        }

        // 3. Perbarui gerakan pintu modular dan hitung ulang pose tulang semua karakter.
        Architecture.UpdateDoors(elapsedSeconds);
        // Pose animasi tetap dihitung untuk semua karakter agar posisinya selalu rapi.
        for ( int entityIndex = 0; entityIndex < _entities.Count; entityIndex++ )
        {
            _entities[entityIndex].UpdateAnimationAndSkeleton(elapsedSeconds);
        }
    }
}
