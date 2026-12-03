namespace Pralaya.Core.World;

/**
 * Bobot campuran 4 jenis permukaan tanah yang disimpan di warna titik sudut (RGBA):
 * R = Rumput (Grass), G = Tanah (Dirt), B = Pasir (Sand), A = Aspal (Asphalt).
 *
 * Shader tanah membaca keempat angka (0..255) ini untuk mencampur 4 tekstur sekaligus.
 * Kartu grafis otomatis menghaluskan nilai di antara titik sudut, sehingga perpindahan
 * dari rumput ke pasir terlihat menyatu dan alami. Tipe byte dipakai agar cocok langsung
 * dengan format warna RGBA 8-bit di kartu grafis.
 *
 * Memakai "readonly record struct" agar nilainya ringan (hanya 4 byte), tidak bisa diubah
 * setelah dibuat (immutable), dan otomatis mendukung perbandingan kesetaraan nilai.
 */
public readonly record struct SplatWeights(byte Grass, byte Dirt, byte Sand, byte Asphalt)
{
    /**
     * Preset 100% satu jenis permukaan (255 = penuh). Karena berbentuk struct kecil (4 byte),
     * membaca properti ini sangat ringan dan tidak membebani memori.
     */
    public static SplatWeights PureGrass => new(255, 0, 0, 0);
    public static SplatWeights PureDirt => new(0, 255, 0, 0);
    public static SplatWeights PureSand => new(0, 0, 255, 0);
    public static SplatWeights PureAsphalt => new(0, 0, 0, 255);

    /**
     * Menormalkan 4 bobot 0..1 menjadi byte berjumlah tepat 255 (sisa pembulatan masuk ke bobot terbesar),
     * karena shader menganggap jumlah RGBA = 1. Semua nol dianggap rumput.
     * Contoh: Normalize(0.5f, 0.5f, 0f, 0f) menghasilkan SplatWeights(128, 127, 0, 0) dengan total 255.
     */
    public static SplatWeights Normalize(float grass, float dirt, float sand, float asphalt)
    {
        var total = grass + dirt + sand + asphalt;
        if ( total <= 0f )
        {
            return PureGrass;
        }

        var grassByte = ( int )MathF.Round(grass / total * 255f);
        var dirtByte = ( int )MathF.Round(dirt / total * 255f);
        var sandByte = ( int )MathF.Round(sand / total * 255f);
        var asphaltByte = ( int )MathF.Round(asphalt / total * 255f);
        var remainder = 255 - ( grassByte + dirtByte + sandByte + asphaltByte );
        var largest = Math.Max(Math.Max(grassByte, dirtByte), Math.Max(sandByte, asphaltByte));
        if ( grassByte == largest )
        {
            grassByte += remainder;
        }
        else if ( dirtByte == largest )
        {
            dirtByte += remainder;
        }
        else if ( sandByte == largest )
        {
            sandByte += remainder;
        }
        else
        {
            asphaltByte += remainder;
        }

        return new SplatWeights(( byte )grassByte, ( byte )dirtByte, ( byte )sandByte, ( byte )asphaltByte);
    }
}

/**
 * Data mentah satu petak tanah besar (chunk) berukuran 32m x 32m dengan jarak titik 1 meter.
 *
 * Kenapa dipisah:
 * Kelas ini hanya menyimpan angka ketinggian dan jenis tanah tanpa kode grafis MonoGame agar bisa dibuat
 * dan diuji di Pralaya.Core; nanti TerrainChunkMesh di Pralaya.Engine yang mengubahnya menjadi mesh 3D.
 *
 * Konteks:
 * Dibuat oleh constructor SimulationWorld (grid 5x5 chunk = 25 chunk), diisi oleh SampleTerrainLayout.Paint()
 * dan MapDefinition.PaintGround(), lalu dibaca sekali oleh TerrainChunkMesh di Engine saat LoadContent.
 * Grid titik 33x33 disimpan dalam satu array memanjang (baris demi baris) agar lebih cepat.
 *
 * Contoh:
 * new TerrainChunkData(1, 0) mencakup area dunia X = 32..64m, Z = 0..32m dengan 1089 titik sudut.
 */
public sealed class TerrainChunkData
{
    // Koordinat petak di grid dunia (bukan meter). Petak (1, 0) dimulai dari X = 32 meter.
    public int ChunkX { get; }
    public int ChunkZ { get; }

    /**
     * Dua array sejajar: nomor urut yang sama berarti merujuk pada titik sudut yang sama.
     * Heights menyimpan tinggi permukaan (meter), Weights menyimpan bobot tekstur tanah.
     */
    public readonly float[] Heights;
    public readonly SplatWeights[] Weights;

    /**
     * Membuat satu petak tanah datar yang seluruhnya berumput pada koordinat tertentu.
     * Parameter chunkX dan chunkZ dikirim dari luar oleh pengelola dunia (SimulationWorld)
     * agar setiap chunk mengetahui posisinya sendiri di grid dunia saat diubah menjadi mesh 3D.
     */
    public TerrainChunkData(int chunkX, int chunkZ)
    {
        ChunkX = chunkX;
        ChunkZ = chunkZ;
        // Total 33 x 33 = 1089 titik sudut dalam satu petak tanah.
        var vertexCount = TerrainConstants.VerticesPerSide * TerrainConstants.VerticesPerSide;
        Heights = new float[vertexCount];
        Weights = new SplatWeights[vertexCount];

        // Isi semua titik dengan nilai awal: tanah rata di ketinggian 0 dan 100% rumput.
        Array.Fill(Heights, TerrainConstants.GroundHeightY);
        Array.Fill(Weights, SplatWeights.PureGrass);
    }

    /**
     * Mengubah koordinat 2D titik di dalam petak (0..32) menjadi nomor urut array 1D
     * dengan rumus: baris * lebar + kolom.
     */
    public int GetVertexIndex(int localX, int localZ) =>
        ( localZ * TerrainConstants.VerticesPerSide ) + localX;

    /**
     * Mengatur ketinggian dan bobot jenis permukaan pada satu titik sudut tertentu.
     */
    public void SetVertex(int localX, int localZ, float heightY, SplatWeights weights)
    {
        var vertexIndex = GetVertexIndex(localX, localZ);
        Heights[vertexIndex] = heightY;
        Weights[vertexIndex] = weights;
    }
}
