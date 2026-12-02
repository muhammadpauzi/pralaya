using System.Numerics;
using Matek.Core.Entities;
using Matek.Core.Spatial;
using Matek.Core.World;

namespace Matek.Core.Simulation;

/// <summary>
/// Dunia simulasi deterministik yang sepenuhnya terpisah dari rendering MonoGame.
/// Berhenti bersih saat <c>isPaused</c> bernilai true.
/// </summary>
/// <remarks>
/// Pola "simulation decoupled from rendering": kelas ini hanya mengurus logika (posisi, AI,
/// animasi) dan tidak pernah menyentuh GraphicsDevice, SpriteBatch, atau polling input.
/// Game loop MonoGame di Matek.Engine memanggil <see cref="Update"/> dari Game.Update(),
/// lalu renderer membaca hasilnya di Game.Draw(). Manfaatnya: bisa diuji headless di
/// Matek.Core.Tests tanpa GPU, dan pause cukup dengan berhenti memanggil logika.
/// "Deterministik" berarti input dan elapsedSeconds yang sama selalu menghasilkan state yang sama.
/// </remarks>
public sealed class SimulationWorld
{
    // Semua entitas; kapasitas awal 64 agar tidak realokasi saat spawn awal.
    private readonly List<SimEntity> _entities = new(64);
    // Penghitung ID berikutnya; mulai 1 sehingga 0 bisa dianggap "tidak ada entitas".
    private int _nextEntityId = 1;

    // --- Subsistem dunia (dibuat sekali, get-only) ---
    // Grid tetangga: sel 4 m, 128 bucket siap pakai. Named argument (cellSize:) memperjelas arti angka.
    public SpatialHashGrid SpatialGrid { get; } = new(cellSize: 4.0f, initialBucketCapacity: 128);
    // Chunk medan pertama di koordinat chunk (0, 0), mencakup X/Z 0..32 m.
    public TerrainChunkData StartingChunk { get; } = new(0, 0);
    // Registri dinding/pintu modular.
    public ModularGrid Architecture { get; } = new();

    // Tampilan read-only daftar entitas untuk renderer/UI.
    public IReadOnlyList<SimEntity> Entities => _entities;
    // Referensi langsung ke entitas pemain agar tidak perlu dicari tiap frame.
    public SimEntity Player { get; }

    // Total waktu simulasi berjalan (detik); tidak bertambah saat pause.
    public float ElapsedSimulationSeconds { get; private set; }
    // Kecepatan pemain dalam m/detik (3.4 = ambang Run di LocomotionAnimator).
    public float PlayerMoveSpeed { get; set; } = 3.4f;

    /// <summary>
    /// Membangun dunia awal: kolam, contoh dinding dengan pintu, dan pemain.
    /// </summary>
    public SimulationWorld()
    {
        // Buat cekungan air awal di chunk 32x32m: pusat di vertex (22, 20), jari-jari 4 m.
        StartingChunk.CarveWaterBasin(centerX: 22, centerZ: 20, radiusMeters: 4.0f);

        // Pasang contoh dinding modular 1.0m + pintu berengsel.
        // Tiga sel berderet di Z = 8 (X = 8, 9, 10): dinding, kusen pintu (indeks 1), dinding.
        Architecture.AddPiece(8, 8, ModularPieceKind.WallSolid, CardinalDirection.North);
        Architecture.AddPiece(9, 8, ModularPieceKind.WallDoorFrame, CardinalDirection.North);
        Architecture.AddPiece(10, 8, ModularPieceKind.WallSolid, CardinalDirection.North);

        // Spawn pemain di (12, 0, 12) meter dengan tampilan penyintas bawaan.
        Player = SpawnEntity(EntityKind.Player, new Vector3(12f, 0f, 12f), CharacterAppearance.DefaultSurvivor());
    }

    /// <summary>
    /// Membuat entitas baru dengan ID unik dan mendaftarkannya ke dunia.
    /// </summary>
    /// <param name="kind">Jenis entitas.</param>
    /// <param name="position">Posisi awal dalam meter.</param>
    /// <param name="appearance">Livery dan gear.</param>
    /// <returns>Entitas yang baru dibuat.</returns>
    /// <remarks>Mengalokasikan objek; panggil saat spawn, bukan setiap frame.</remarks>
    public SimEntity SpawnEntity(EntityKind kind, Vector3 position, CharacterAppearance appearance)
    {
        // _nextEntityId++ (post-increment): memakai nilai lama sebagai ID, lalu menaikkan penghitung.
        var entity = new SimEntity(_nextEntityId++, kind, position, appearance);
        _entities.Add(entity);
        return entity;
    }

    /// <summary>
    /// Memajukan simulasi sebesar <paramref name="elapsedSeconds"/>.
    /// Tidak melakukan apa pun saat <paramref name="isPaused"/> bernilai true.
    /// </summary>
    /// <param name="elapsedSeconds">Durasi tick dalam detik (biasanya dari GameTime.ElapsedGameTime).</param>
    /// <param name="playerMoveInput">
    /// Arah gerak di bidang tanah: X = sumbu X dunia, Y = sumbu Z dunia. Pemanggil (lapisan input)
    /// yang bertanggung jawab memutar input layar ke orientasi kamera isometrik.
    /// </param>
    /// <param name="isPaused">True bila menu pause terbuka.</param>
    /// <remarks>Hot loop: tidak ada alokasi heap di sini.</remarks>
    public void Update(float elapsedSeconds, Vector2 playerMoveInput, bool isPaused)
    {
        // Guard clause: berhenti total saat pause, dan abaikan tick nol/negatif yang tidak bermakna.
        if ( isPaused || elapsedSeconds <= 0f )
        {
            return;
        }

        ElapsedSimulationSeconds += elapsedSeconds;

        // 1. Perbarui gerak pemain berdasarkan input arah isometrik.
        // LengthSquared lebih murah dari Length (tanpa akar). Ambang 0.001 (panjang ≈ 0.03)
        // menyaring noise stik analog dan mencegah Normalize pada vektor nol (hasil NaN).
        if ( playerMoveInput.LengthSquared() > 0.001f )
        {
            // Normalize = panjang 1, jadi gerak diagonal tidak lebih cepat (√2) dari gerak lurus.
            Vector2 moveDirection = Vector2.Normalize(playerMoveInput);
            // Petakan input 2D ke bidang tanah 3D: Y input menjadi Z dunia, Y dunia tetap 0.
            Player.Forward = new Vector3(moveDirection.X, 0f, moveDirection.Y);
            Player.Velocity = new Vector3(moveDirection.X * PlayerMoveSpeed, 0f, moveDirection.Y * PlayerMoveSpeed);
            // Integrasi Euler: posisi += kecepatan * waktu. Mengalikan dengan elapsedSeconds
            // membuat kecepatan sama di 30 fps maupun 144 fps.
            Player.Position += Player.Velocity * elapsedSeconds;
        }
        else
        {
            // Tanpa input: berhenti. Forward tidak diubah agar karakter tetap menghadap arah terakhir.
            Player.Velocity = Vector3.Zero;
        }

        // 2. Bangun ulang SpatialHashGrid tanpa alokasi baru.
        // Dibangun ulang tiap tick (bukan diperbarui per entitas) karena sederhana dan murah.
        SpatialGrid.Clear();
        for ( int entityIndex = 0; entityIndex < _entities.Count; entityIndex++ )
        {
            SimEntity entity = _entities[entityIndex];
            // Entitas mati tidak dimasukkan, jadi tidak muncul di query tetangga.
            if ( entity.IsAlive )
            {
                // Yang disimpan indeks list (bukan objek) agar bucket tetap List<int> yang ringan.
                SpatialGrid.Insert(entityIndex, entity.Position.X, entity.Position.Z);
            }
        }

        // 3. Perbarui pintu modular & pose 19-bone seluruh entitas.
        Architecture.UpdateDoors(elapsedSeconds);
        // Animasi tetap dihitung untuk semua entitas (termasuk yang mati) agar pose selalu valid.
        for ( int entityIndex = 0; entityIndex < _entities.Count; entityIndex++ )
        {
            _entities[entityIndex].UpdateAnimationAndSkeleton(elapsedSeconds);
        }
    }
}
