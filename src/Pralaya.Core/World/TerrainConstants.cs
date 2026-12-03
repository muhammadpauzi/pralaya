namespace Pralaya.Core.World;

/**
 * Kumpulan angka ukuran tetap untuk dunia game (tanah dan bangunan).
 * Satuannya 1 unit = 1 meter, sama dengan ukuran di Blender agar aset 3D pas tanpa diubah lagi.
 *
 * Kenapa dipisah:
 * Dipisah ke file tersendiri sebagai satu sumber kebenaran (single source of truth) agar
 * TerrainChunkData, ModularGrid, SimulationWorld, dan pembuat mesh di Engine selalu memakai
 * ukuran yang sama persis. "static class" hanya berfungsi sebagai wadah konstanta dan tidak bisa
 * dibuat menjadi objek; "const" membuat nilainya langsung disematkan saat kompilasi.
 *
 * Konteks:
 * Dipakai di hampir seluruh subsistem dunia dan fisika (SimulationWorld, MapDefinition, SampleTerrainLayout,
 * FurnitureFootprints, TerrainChunkMesh) untuk menyamakan skala meter dan grid 1m.
 *
 * Contoh:
 * Chunk (1, 0) mulai di X = 1 * ChunkSizeMeters (32m), dan dinding setebal WallThicknessMeters (0.15m)
 * menempati tepi belakang sel 1m (ModularGridMeters).
 */
public static class TerrainConstants
{
    /**
     * Ukuran satu petak tanah besar (chunk).
     * Satu petak berukuran 32m x 32m dan digambar ke layar dalam satu perintah gambar sekaligus.
     */
    public const int ChunkSizeMeters = 32;
    // Jarak antar titik sudut (vertex) pada permukaan tanah: 1 meter.
    public const float VertexSpacingMeters = 1.0f;
    // Jumlah titik per sisi adalah jumlah petak kecil + 1 (32 petak butuh 33 titik, seperti tiang pagar).
    public const int VerticesPerSide = ChunkSizeMeters + 1; // 33x33 vertices per 32x32m chunk

    // Ketinggian permukaan (sumbu Y mengarah ke atas, dalam meter).
    public const float GroundHeightY = 0.0f;
    // Dasar kolam berada 15 cm di bawah permukaan tanah.
    public const float WaterBedDepthY = -0.15f;
    /**
     * Permukaan air transparan diletakkan 4 cm di bawah tanah, sehingga air tampak sedalam 11 cm
     * dan tepiannya tidak berkedip karena bertabrakan dengan permukaan tanah.
     */
    public const float WaterPlaneHeightY = -0.04f;

    // Ukuran bangunan modular (dinding, pintu, jendela): 1 kotak grid = 1 meter.
    public const float ModularGridMeters = 1.0f;
    // Lebar satu potongan dinding sama dengan satu kotak grid.
    public const float WallWidthMeters = 1.0f;
    // Tinggi dinding 2.8 meter (kira-kira setinggi plafon rumah).
    public const float WallHeightMeters = 2.8f;
    // Tinggi lis bawah dinding (plinth) adalah 25 cm.
    public const float WallPlinthHeightMeters = 0.25f;
    // Tebal dinding 15 cm, mengisi pita belakang sel (sama dengan tools/blender/architecture/generate_modular_walls.py).
    public const float WallThicknessMeters = 0.15f;
    // Setengah lebar ruang lewat di kusen pintu (0.84m lubang dikurangi kusen 4cm tiap sisi = 0.76m).
    public const float DoorPassageHalfWidthMeters = 0.38f;
}
