namespace Matek.Core.World;

/// <summary>
/// Bobot splatting 4-channel yang dipetakan ke VertexColor RGBA:
/// R = Grass, G = Dirt, B = Sand, A = Asphalt.
/// </summary>
/// <remarks>
/// Texture splatting: tiap vertex menyimpan seberapa banyak (0..255) tiap tekstur tanah terlihat.
/// Shader TerrainSplat.fx membaca keempat bobot dari warna vertex lalu mencampur 4 tekstur;
/// GPU menginterpolasi bobot antar vertex sehingga transisi rumput ke pasir jadi halus.
/// <para>
/// <c>readonly record struct</c>: value type 4 byte yang tidak bisa diubah setelah dibuat,
/// dan compiler otomatis membuatkan constructor, Equals, ToString, dan operator ==.
/// Tipe <c>byte</c> dipilih karena cocok 1:1 dengan format Color RGBA8 di GPU.
/// </para>
/// </remarks>
/// <param name="Grass">Bobot rumput (channel R).</param>
/// <param name="Dirt">Bobot tanah (channel G).</param>
/// <param name="Sand">Bobot pasir (channel B).</param>
/// <param name="Asphalt">Bobot aspal (channel A).</param>
public readonly record struct SplatWeights(byte Grass, byte Dirt, byte Sand, byte Asphalt)
{
    // Preset 100% satu material (255 = penuh). Property "=>" membuat nilai baru tiap dibaca,
    // tapi karena struct, itu hanya salinan 4 byte di stack (tanpa alokasi GC).
    public static SplatWeights PureGrass => new(255, 0, 0, 0);
    public static SplatWeights PureDirt => new(0, 255, 0, 0);
    public static SplatWeights PureSand => new(0, 0, 255, 0);
    public static SplatWeights PureAsphalt => new(0, 0, 0, 255);
}

/// <summary>
/// Representasi data murni chunk medan 32m x 32m (jarak vertex 1m) untuk 1 draw call per chunk.
/// </summary>
/// <remarks>
/// "Data murni" artinya tidak ada VertexBuffer/GraphicsDevice di sini (Matek.Core bebas MonoGame).
/// Matek.Engine (TerrainChunkMesh) membaca array ini lalu membangun mesh GPU.
/// Grid vertex 33x33 disimpan dalam array 1D (row-major): lebih cepat dan hemat
/// dibanding array 2D <c>float[,]</c> atau jagged array.
/// </remarks>
public sealed class TerrainChunkData
{
    // Koordinat chunk di grid chunk (bukan meter). Chunk (1, 0) dimulai di X = 32 m.
    public int ChunkX { get; }
    public int ChunkZ { get; }

    // Array paralel: indeks yang sama = vertex yang sama.
    // Tinggi tiap vertex (sumbu Y, meter).
    public readonly float[] Heights;
    // Bobot material tiap vertex untuk splatting.
    public readonly SplatWeights[] Weights;

    /// <summary>
    /// Membuat chunk datar berumput penuh pada koordinat chunk yang diberikan.
    /// </summary>
    /// <param name="chunkX">Indeks chunk di sumbu X.</param>
    /// <param name="chunkZ">Indeks chunk di sumbu Z.</param>
    public TerrainChunkData(int chunkX, int chunkZ)
    {
        ChunkX = chunkX;
        ChunkZ = chunkZ;
        // 33 x 33 = 1089 vertex per chunk.
        int vertexCount = TerrainConstants.VerticesPerSide * TerrainConstants.VerticesPerSide;
        Heights = new float[vertexCount];
        Weights = new SplatWeights[vertexCount];

        // Array.Fill mengisi semua elemen dengan nilai awal: tanah rata di Y = 0, semuanya rumput.
        Array.Fill(Heights, TerrainConstants.GroundHeightY);
        Array.Fill(Weights, SplatWeights.PureGrass);
    }

    /// <summary>
    /// Mengubah koordinat vertex 2D (lokal di chunk) menjadi indeks array 1D.
    /// </summary>
    /// <param name="localX">Kolom vertex, 0..32.</param>
    /// <param name="localZ">Baris vertex, 0..32.</param>
    /// <returns>Indeks row-major: baris * lebar + kolom.</returns>
    public int GetVertexIndex(int localX, int localZ) =>
        ( localZ * TerrainConstants.VerticesPerSide ) + localX;

    /// <summary>
    /// Menetapkan tinggi dan bobot material satu vertex.
    /// </summary>
    /// <param name="localX">Kolom vertex, 0..32.</param>
    /// <param name="localZ">Baris vertex, 0..32.</param>
    /// <param name="heightY">Tinggi baru dalam meter.</param>
    /// <param name="weights">Bobot splatting baru.</param>
    public void SetVertex(int localX, int localZ, float heightY, SplatWeights weights)
    {
        int vertexIndex = GetVertexIndex(localX, localZ);
        Heights[vertexIndex] = heightY;
        Weights[vertexIndex] = weights;
    }

    /// <summary>
    /// Mengukir cekungan air dangkal di Y = -0.15m dengan tepian pasir/tanah,
    /// yang nantinya dipotong bidang air transparan di Y = -0.04m.
    /// </summary>
    /// <param name="centerX">Kolom vertex pusat kolam (lokal, meter).</param>
    /// <param name="centerZ">Baris vertex pusat kolam (lokal, meter).</param>
    /// <param name="radiusMeters">Jari-jari dasar kolam dalam meter.</param>
    public void CarveWaterBasin(int centerX, int centerZ, float radiusMeters)
    {
        // Membandingkan jarak KUADRAT menghindari MathF.Sqrt di tiap vertex (lebih cepat, hasil sama).
        float radiusSquared = radiusMeters * radiusMeters;
        // Cincin tepian selebar 2 m di luar kolam.
        float bankRadiusSquared = ( radiusMeters + 2.0f ) * ( radiusMeters + 2.0f );

        // Telusuri semua vertex: Z di loop luar dan X di loop dalam agar akses array berurutan
        // sesuai tata letak row-major (ramah cache CPU).
        for ( int localZ = 0; localZ < TerrainConstants.VerticesPerSide; localZ++ )
        {
            for ( int localX = 0; localX < TerrainConstants.VerticesPerSide; localX++ )
            {
                // Jarak kuadrat Pythagoras dari vertex ke pusat kolam (jarak vertex 1 m, jadi indeks = meter).
                float deltaX = localX - centerX;
                float deltaZ = localZ - centerZ;
                float distanceSquared = ( deltaX * deltaX ) + ( deltaZ * deltaZ );

                if ( distanceSquared <= radiusSquared )
                {
                    // Di dalam lingkaran: turunkan ke dasar kolam dan beri pasir.
                    SetVertex(localX, localZ, TerrainConstants.WaterBedDepthY, SplatWeights.PureSand);
                }
                else if ( distanceSquared <= bankRadiusSquared )
                {
                    // Di cincin tepian: tetap di tinggi tanah, campuran rumput/tanah/pasir
                    // (80 + 120 + 55 = 255) agar transisi ke pasir kolam terlihat alami.
                    SetVertex(localX, localZ, TerrainConstants.GroundHeightY, new SplatWeights(80, 120, 55, 0));
                }
                // Di luar tepian: vertex dibiarkan apa adanya.
            }
        }
    }
}
