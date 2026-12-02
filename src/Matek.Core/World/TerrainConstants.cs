namespace Matek.Core.World;

/// <summary>
/// Kumpulan konstanta ukuran dunia (medan dan arsitektur modular). Satuan: 1 unit = 1 meter,
/// sama dengan skala Blender (1 Blender Unit = 1 Meter) agar aset .glb pas tanpa konversi.
/// </summary>
/// <remarks>
/// <c>static class</c> tidak bisa di-instansiasi; ia hanya wadah konstanta.
/// <c>const</c> dinilai saat compile dan "ditanam" langsung ke kode pemanggil,
/// jadi tidak ada biaya baca field saat runtime.
/// </remarks>
public static class TerrainConstants
{
    // --- Ukuran chunk medan ---
    // Satu chunk = persegi 32m x 32m; satu chunk digambar dengan 1 draw call.
    public const int ChunkSizeMeters = 32;
    // Jarak antar vertex grid medan: 1 meter.
    public const float VertexSpacingMeters = 1.0f;
    // Jumlah vertex per sisi = jumlah segmen + 1 (32 segmen butuh 33 titik, seperti tiang pagar).
    public const int VerticesPerSide = ChunkSizeMeters + 1; // 33x33 vertices per 32x32m chunk

    // --- Ketinggian (sumbu Y ke atas, dalam meter) ---
    // Permukaan tanah normal.
    public const float GroundHeightY = 0.0f;
    // Dasar kolam: 15 cm di bawah tanah.
    public const float WaterBedDepthY = -0.15f;
    // Bidang air transparan 4 cm di bawah tanah, sehingga kedalaman air terlihat ~11 cm
    // dan tepi air tidak berkedip (z-fighting) dengan permukaan tanah.
    public const float WaterPlaneHeightY = -0.04f;

    // --- Arsitektur modular (dinding, pintu, jendela) ---
    // Ukuran satu sel grid bangunan: 1 meter.
    public const float ModularGridMeters = 1.0f;
    // Lebar satu potongan dinding = satu sel grid.
    public const float WallWidthMeters = 1.0f;
    // Tinggi dinding 2.8 m (kira-kira tinggi plafon rumah).
    public const float WallHeightMeters = 2.8f;
    // Tinggi plinth (alas/list bawah dinding) 25 cm.
    public const float WallPlinthHeightMeters = 0.25f;
}
