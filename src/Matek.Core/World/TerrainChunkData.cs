namespace Matek.Core.World;

/**
 * Bobot campuran 4 jenis permukaan tanah yang disimpan di warna titik sudut (RGBA):
 * R = Rumput (Grass), G = Tanah (Dirt), B = Pasir (Sand), A = Aspal (Asphalt).
 *
 * Shader tanah membaca keempat angka (0..255) ini untuk mencampur 4 tekstur sekaligus.
 * Kartu grafis otomatis menghaluskan nilai di antara titik sudut, sehingga perpindahan
 * dari rumput ke pasir terlihat menyatu dan alami. Tipe byte dipakai agar cocok langsung
 * dengan format warna RGBA 8-bit di kartu grafis.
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
}

/**
 * Data mentah satu petak tanah besar (chunk) berukuran 32m x 32m dengan jarak titik 1 meter.
 * Kelas ini hanya menyimpan angka ketinggian dan jenis tanah tanpa kode grafis MonoGame;
 * nanti TerrainChunkMesh di Matek.Engine yang mengubahnya menjadi bentuk 3D untuk digambar.
 * Grid titik 33x33 disimpan dalam satu array memanjang (baris demi baris) agar lebih cepat.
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
     */
    public TerrainChunkData(int chunkX, int chunkZ)
    {
        ChunkX = chunkX;
        ChunkZ = chunkZ;
        // Total 33 x 33 = 1089 titik sudut dalam satu petak tanah.
        int vertexCount = TerrainConstants.VerticesPerSide * TerrainConstants.VerticesPerSide;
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
        int vertexIndex = GetVertexIndex(localX, localZ);
        Heights[vertexIndex] = heightY;
        Weights[vertexIndex] = weights;
    }

    /**
     * Mengukir cekungan kolam dangkal sedalam -0.15m dengan tepian campuran pasir dan tanah,
     * yang nantinya akan diisi permukaan air transparan di ketinggian -0.04m.
     */
    public void CarveWaterBasin(int centerX, int centerZ, float radiusMeters)
    {
        // Memakai jarak kuadrat agar tidak perlu menghitung akar kuadrat di setiap titik (lebih cepat).
        float radiusSquared = radiusMeters * radiusMeters;
        // Cincin tepian kolam selebar 2 meter di luar lingkaran utama.
        float bankRadiusSquared = ( radiusMeters + 2.0f ) * ( radiusMeters + 2.0f );

        /**
         * Periksa semua titik baris demi baris (Z di luar, X di dalam) agar pembacaan array
         * berurutan dan ramah terhadap memori CPU.
         */
        for ( int localZ = 0; localZ < TerrainConstants.VerticesPerSide; localZ++ )
        {
            for ( int localX = 0; localX < TerrainConstants.VerticesPerSide; localX++ )
            {
                // Hitung jarak kuadrat dari titik ini ke pusat kolam (jarak antar titik 1 meter).
                float deltaX = localX - centerX;
                float deltaZ = localZ - centerZ;
                float distanceSquared = ( deltaX * deltaX ) + ( deltaZ * deltaZ );

                if ( distanceSquared <= radiusSquared )
                {
                    // Di dalam kolam: turunkan tanah menjadi dasar kolam dan beri tekstur pasir penuh.
                    SetVertex(localX, localZ, TerrainConstants.WaterBedDepthY, SplatWeights.PureSand);
                }
                else if ( distanceSquared <= bankRadiusSquared )
                {
                    /**
                     * Di tepian kolam: tinggi tetap sejajar tanah, dengan campuran rumput, tanah,
                     * dan pasir (80 + 120 + 55 = 255) agar pinggiran kolam terlihat alami.
                     */
                    SetVertex(localX, localZ, TerrainConstants.GroundHeightY, new SplatWeights(80, 120, 55, 0));
                }
                // Titik di luar area tepian dibiarkan tetap seperti semula.
            }
        }
    }
}
