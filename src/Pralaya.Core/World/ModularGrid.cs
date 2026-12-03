using System.Numerics;

namespace Pralaya.Core.World;

/**
 * Jenis potongan bangunan modular yang menempati satu kotak grid berukuran 1.0 meter.
 */
public enum ModularPieceKind : byte
{
    // Dinding polos utuh.
    WallSolid = 0,     // Lebar 1.0m x Tinggi 2.8m dengan plinth dasar 0.25m
    // Kusen pintu; satu-satunya jenis potongan yang daun pintunya bisa dibuka atau ditutup.
    WallDoorFrame = 1, // Kusen statis berpasangan dengan Door_Leaf berengsel kiri
    // Dinding dengan lubang jendela.
    WallWindow = 2
}

/**
 * Arah hadap potongan bangunan, berputar searah jarum jam setiap 90 derajat.
 * Angkanya berurutan 0..3 agar sudut putarannya mudah dihitung (nilai * 90 derajat).
 */
public enum CardinalDirection : byte
{
    North = 0, // 0 deg
    East = 1,  // 90 deg
    South = 2, // 180 deg
    West = 3   // 270 deg
}

/**
 * Data satu potongan bangunan di grid: koordinat kotak, jenis, arah hadap, dan status pintu.
 *
 * Dibuat sebagai struct agar tersimpan rapat dan ringan di memori. Karena struct selalu
 * menghasilkan salinan saat diambil dari daftar, perubahan harus ditulis balik ke daftarnya.
 */
public struct ModularCellPiece
{
    // Koordinat kotak grid dalam bilangan bulat (1 kotak = 1 meter).
    public int GridX;
    public int GridZ;
    // Jenis potongan bangunan dan arah hadapnya.
    public ModularPieceKind Kind;
    public CardinalDirection Facing;
    // Status target pintu: true berarti pintu sedang ingin dibuka.
    public bool IsDoorOpen;
    // Sudut bukaan daun pintu saat ini (radian), digerakkan bertahap oleh UpdateDoors.
    public float DoorOpenAngleRadians;

    /**
     * Posisi pojok kotak ini di dunia 3D dalam satuan meter (di permukaan tanah Y = 0).
     * Kata "readonly" menandakan properti ini hanya membaca dan tidak mengubah isi struct.
     */
    public readonly Vector3 WorldOrigin =>
        new(GridX * TerrainConstants.ModularGridMeters, 0f, GridZ * TerrainConstants.ModularGridMeters);

    // Sudut hadap dalam satuan radian: nilai arah (0..3) dikali seperempat lingkaran (π/2).
    // Putarannya searah jarum jam dilihat dari atas, jadi Engine memakai CreateRotationY(-FacingRadians) (XNA positif = berlawanan).
    public readonly float FacingRadians => ( int )Facing * ( MathF.PI * 0.5f );
}

/**
 * Daftar pengelola bangunan grid modular 1.0m untuk dinding, kusen, dan pintu berengsel.
 * Kelas ini hanya menyimpan data dan logika; bagian gambar di Pralaya.Engine yang membaca
 * daftar Pieces untuk menampilkan model 3D di layar.
 *
 * Kenapa dipisah:
 * Dipisah dari ModularCellPiece (data satu sel) agar ada satu pengelola terpusat yang menjaga
 * konsistensi daftar bangunan. Dibuat "sealed" dan hanya mengekspos IReadOnlyList agar pihak luar
 * tidak bisa menambah atau mengubah isi daftar sembarangan tanpa lewat method resmi.
 *
 * Konteks:
 * Dimiliki oleh SimulationWorld.Architecture. Diisi saat dunia dibuat dari MapDefinition.Walls,
 * collider-nya dibangun oleh SimulationWorld.RebuildStaticColliders(), pintunya digerakkan setiap frame
 * lewat SimulationWorld.Update() -> UpdateDoors(), dan Pieces dibaca oleh renderer Engine.
 *
 * Contoh:
 * AddPiece(20, 12, ModularPieceKind.WallDoorFrame, CardinalDirection.North) menaruh kusen pintu di sel (20, 12);
 * memanggil ToggleDoor(0) lalu UpdateDoors(0.31f) memutar daun pintu hingga terbuka 90 derajat (π/2 radian).
 */
public sealed class ModularGrid
{
    // Kapasitas awal 64 agar daftar tidak perlu memperbesar memorinya saat membangun rumah kecil.
    private readonly List<ModularCellPiece> _pieces = new(64);
    // Hanya boleh dibaca dari luar agar pihak luar tidak bisa menambah atau menghapus sembarangan.
    public IReadOnlyList<ModularCellPiece> Pieces => _pieces;

    /**
     * Menambahkan satu potongan bangunan baru ke grid. Jika berupa pintu, awalnya tertutup.
     * Koordinat (gridX, gridZ), jenis potongan (kind), dan arah hadap (facing) dikirim dari luar
     * agar pemanggil bebas menyusun tata letak bangunan tanpa terikat aturan penempatan tertentu.
     */
    public void AddPiece(int gridX, int gridZ, ModularPieceKind kind, CardinalDirection facing)
    {
        // Status pintu yang tidak ditulis di sini otomatis bernilai awal false dan 0.
        _pieces.Add(new ModularCellPiece
        {
            GridX = gridX,
            GridZ = gridZ,
            Kind = kind,
            Facing = facing,
        });
    }

    /**
     * Membalik status buka/tutup pintu pada nomor urut tertentu.
     * Jika nomor urutnya di luar batas atau bukan pintu, perintah ini diabaikan.
     */
    public void ToggleDoor(int pieceIndex)
    {
        /**
         * Mengubah ke uint membuat angka negatif berubah menjadi sangat besar, sehingga satu
         * pengecekan ini sekaligus memastikan pieceIndex tidak negatif dan tidak melebihi jumlah isi.
         */
        if ( ( uint )pieceIndex >= ( uint )_pieces.Count )
        {
            return;
        }

        // Ambil salinan data potongan dari daftar.
        var piece = _pieces[pieceIndex];
        // Hanya kusen pintu yang memiliki daun pintu yang bisa digerakkan.
        if ( piece.Kind != ModularPieceKind.WallDoorFrame )
        {
            return;
        }

        // Ubah status targetnya saja; gerakan memutar pintunya dikerjakan bertahap di UpdateDoors.
        piece.IsDoorOpen = !piece.IsDoorOpen;
        // Simpan balik salinan yang sudah diubah ke daftar agar perubahannya tidak hilang.
        _pieces[pieceIndex] = piece;
    }

    /**
     * Menggerakkan semua daun pintu secara halus menuju sudut targetnya dengan kecepatan tetap.
     * Parameter elapsedSeconds dikirim dari langkah simulasi agar gerakan pintu ikut berhenti saat pause.
     * Kecepatan bawaan angularSpeed = 5.0 rad/detik membuat pintu terbuka 90 derajat dalam sekitar 0.31 detik.
     */
    public void UpdateDoors(float elapsedSeconds, float angularSpeed = 5.0f)
    {
        // Memakai loop for dengan indeks agar bisa menulis balik perubahan struct ke dalam daftar.
        for ( var pieceIndex = 0; pieceIndex < _pieces.Count; pieceIndex++ )
        {
            var piece = _pieces[pieceIndex];
            // Lewati potongan bangunan yang bukan pintu.
            if ( piece.Kind != ModularPieceKind.WallDoorFrame )
            {
                continue;
            }

            // Sudut target: terbuka penuh = 90 derajat (π/2 radian), tertutup = 0.
            var targetAngle = piece.IsDoorOpen ? MathF.PI * 0.5f : 0f;
            // Selisih sudut yang masih harus ditempuh (bisa negatif saat pintu menutup).
            var angleDelta = targetAngle - piece.DoorOpenAngleRadians;
            // Jarak putar maksimal pada langkah ini, agar kecepatan pintu sama di semua frame rate.
            var maxStep = angularSpeed * elapsedSeconds;

            if ( MathF.Abs(angleDelta) <= maxStep )
            {
                // Jika sudah sangat dekat, langsung kunci tepat di sudut target agar tidak bergetar.
                piece.DoorOpenAngleRadians = targetAngle;
            }
            else
            {
                // Putar sebesar maxStep ke arah target (+1 atau -1 sesuai tanda selisih sudut).
                piece.DoorOpenAngleRadians += MathF.Sign(angleDelta) * maxStep;
            }

            // Simpan balik data potongan yang sudut pintunya sudah diperbarui.
            _pieces[pieceIndex] = piece;
        }
    }
}
