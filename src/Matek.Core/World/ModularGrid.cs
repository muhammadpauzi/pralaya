using System.Numerics;

namespace Matek.Core.World;

/// <summary>
/// Jenis potongan bangunan modular yang menempati satu sel grid 1.0 m.
/// </summary>
public enum ModularPieceKind : byte
{
    // Dinding polos.
    WallSolid = 0,     // Lebar 1.0m x Tinggi 2.8m dengan plinth dasar 0.25m
    // Satu-satunya jenis yang bisa dibuka/ditutup (lihat ToggleDoor dan UpdateDoors).
    WallDoorFrame = 1, // Kusen statis berpasangan dengan Door_Leaf berengsel kiri
    // Dinding dengan lubang jendela.
    WallWindow = 2
}

/// <summary>
/// Arah hadap potongan modular, berputar searah jarum jam tiap 90 derajat.
/// </summary>
/// <remarks>
/// Nilai 0..3 sengaja berurutan supaya sudut cukup dihitung <c>nilai * 90°</c>
/// (lihat <see cref="ModularCellPiece.FacingRadians"/>), tanpa switch.
/// </remarks>
public enum CardinalDirection : byte
{
    North = 0, // 0 deg
    East = 1,  // 90 deg
    South = 2, // 180 deg
    West = 3   // 270 deg
}

/// <summary>
/// Data satu potongan bangunan di grid: posisi sel, jenis, arah, dan status pintu.
/// </summary>
/// <remarks>
/// Berupa <c>struct</c> agar semua potongan tersimpan rapat dalam satu List tanpa objek terpisah
/// di heap. Konsekuensinya: membaca dari List menghasilkan SALINAN, jadi setelah diubah
/// salinan itu harus ditulis balik (pola "baca, ubah, tulis balik" di ModularGrid).
/// </remarks>
public struct ModularCellPiece
{
    // Koordinat sel grid (indeks integer, 1 sel = 1 m).
    public int GridX;
    public int GridZ;
    // Jenis potongan dan arah hadapnya.
    public ModularPieceKind Kind;
    public CardinalDirection Facing;
    // Status target pintu: true = ingin terbuka.
    public bool IsDoorOpen;
    // Sudut daun pintu saat ini (radian), dianimasikan menuju target oleh UpdateDoors.
    public float DoorOpenAngleRadians;

    // Posisi pojok sel dalam meter (Y = 0, di atas tanah).
    // "readonly" pada member struct menjanjikan tidak mengubah field, sehingga compiler
    // tidak perlu membuat salinan defensif saat dipanggil dari konteks readonly.
    public readonly Vector3 WorldOrigin =>
        new(GridX * TerrainConstants.ModularGridMeters, 0f, GridZ * TerrainConstants.ModularGridMeters);

    // Sudut hadap dalam radian: nilai enum (0..3) dikali π/2 (90°).
    public readonly float FacingRadians => ( int )Facing * ( MathF.PI * 0.5f );
}

/// <summary>
/// Registri arsitektur grid modular 1.0m untuk dinding, kusen pintu, dan daun pintu berengsel.
/// </summary>
/// <remarks>
/// Hanya menyimpan data dan logika (tanpa rendering), sesuai aturan Matek.Core.
/// Renderer membaca <see cref="Pieces"/> untuk menggambar mesh .glb di tiap sel.
/// </remarks>
public sealed class ModularGrid
{
    // Kapasitas awal 64 agar List tidak perlu tumbuh (realokasi) saat bangunan kecil dibuat.
    private readonly List<ModularCellPiece> _pieces = new(64);
    // Diekspos sebagai IReadOnlyList: pihak luar bisa membaca tapi tidak bisa Add/Remove langsung.
    public IReadOnlyList<ModularCellPiece> Pieces => _pieces;

    /// <summary>
    /// Menambah satu potongan bangunan ke grid. Pintu dimulai dalam keadaan tertutup.
    /// </summary>
    /// <param name="gridX">Kolom sel.</param>
    /// <param name="gridZ">Baris sel.</param>
    /// <param name="kind">Jenis potongan.</param>
    /// <param name="facing">Arah hadap.</param>
    public void AddPiece(int gridX, int gridZ, ModularPieceKind kind, CardinalDirection facing)
    {
        // Object initializer; field yang tidak disebut (IsDoorOpen, DoorOpenAngleRadians) bernilai default false/0.
        _pieces.Add(new ModularCellPiece
        {
            GridX = gridX,
            GridZ = gridZ,
            Kind = kind,
            Facing = facing,
        });
    }

    /// <summary>
    /// Membalik status buka/tutup pintu pada indeks tertentu. Indeks tidak valid atau bukan pintu diabaikan.
    /// </summary>
    /// <param name="pieceIndex">Indeks di <see cref="Pieces"/>.</param>
    public void ToggleDoor(int pieceIndex)
    {
        // Trik cast ke uint: angka negatif menjadi sangat besar, jadi satu perbandingan
        // sekaligus memeriksa "pieceIndex < 0" dan "pieceIndex >= Count".
        if ( ( uint )pieceIndex >= ( uint )_pieces.Count )
        {
            return;
        }

        // Ambil SALINAN struct dari List.
        ModularCellPiece piece = _pieces[pieceIndex];
        // Hanya kusen pintu yang punya daun pintu.
        if ( piece.Kind != ModularPieceKind.WallDoorFrame )
        {
            return;
        }

        // Ubah target saja; animasi sudutnya dikerjakan UpdateDoors.
        piece.IsDoorOpen = !piece.IsDoorOpen;
        // Tulis balik salinan ke List, kalau tidak perubahan hilang.
        _pieces[pieceIndex] = piece;
    }

    /// <summary>
    /// Menganimasikan semua daun pintu menuju sudut targetnya dengan kecepatan konstan.
    /// </summary>
    /// <param name="elapsedSeconds">Durasi tick dalam detik.</param>
    /// <param name="angularSpeed">
    /// Kecepatan putar dalam radian/detik. Default 5.0: membuka 90° (π/2 ≈ 1.57 rad) butuh ≈ 0.31 detik.
    /// </param>
    public void UpdateDoors(float elapsedSeconds, float angularSpeed = 5.0f)
    {
        // Loop for dengan indeks (bukan foreach) agar bisa menulis balik ke List dan tanpa alokasi enumerator.
        for ( int pieceIndex = 0; pieceIndex < _pieces.Count; pieceIndex++ )
        {
            ModularCellPiece piece = _pieces[pieceIndex];
            // Lewati potongan yang bukan pintu.
            if ( piece.Kind != ModularPieceKind.WallDoorFrame )
            {
                continue;
            }

            // Target: terbuka = 90° (π/2 rad), tertutup = 0.
            float targetAngle = piece.IsDoorOpen ? MathF.PI * 0.5f : 0f;
            // Sisa sudut yang harus ditempuh (bisa negatif saat menutup).
            float angleDelta = targetAngle - piece.DoorOpenAngleRadians;
            // Langkah maksimum tick ini = kecepatan * waktu; membuat gerak tidak bergantung frame rate.
            float maxStep = angularSpeed * elapsedSeconds;

            if ( MathF.Abs(angleDelta) <= maxStep )
            {
                // Sudah cukup dekat: kunci tepat di target agar tidak bergetar melewati target (overshoot).
                piece.DoorOpenAngleRadians = targetAngle;
            }
            else
            {
                // Melangkah sebesar maxStep ke arah target; MathF.Sign memberi +1 atau -1.
                piece.DoorOpenAngleRadians += MathF.Sign(angleDelta) * maxStep;
            }

            // Tulis balik salinan struct yang sudah diperbarui.
            _pieces[pieceIndex] = piece;
        }
    }
}
