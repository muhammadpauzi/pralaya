namespace Pralaya.Core.World;

/**
 * Tata letak tanah contoh untuk dunia awal, dihitung dari koordinat DUNIA (meter), bukan koordinat lokal chunk.
 * Karena itu titik di tepi chunk (lokal 32 di chunk n = lokal 0 di chunk n+1) selalu bernilai sama dan sambungannya mulus.
 *
 * Kenapa dipisah:
 * Dipisah dari TerrainChunkData (wadah data mentah) dan MapDefinition (peta JSON buatan tangan) agar
 * tata letak prosedural awal mudah diganti atau ditimpa tanpa mengubah struktur chunk maupun simulasi.
 *
 * Konteks:
 * Dipanggil oleh constructor SimulationWorld lewat Paint(chunk) untuk setiap chunk dunia sebelum
 * MapDefinition.PaintGround(chunk) menimpa area peta buatan tangan (jika ada).
 *
 * Isinya dirancang agar terlihat bagus dari kamera isometrik di sekitar titik muncul pemain (12.5, 12.5):
 * - Dasar rumput dengan bercak tanah acak (noise) supaya tidak terlihat seperti karpet hijau polos.
 * - Jalan aspal sedikit berkelok di X sekitar 4 m, dengan bahu jalan tanah + pasir.
 * - Jalan setapak (tanah terinjak bercampur pasir) dari jalan aspal melewati area peti ke tenggara.
 * - Sungai kering berkelok di Z sekitar 4 m yang melebar menjadi kolam di (20, 3): dasarnya diturunkan sampai
 *   WaterBedDepthY dan tepiannya pasir. Shader menggambar kerikil sungai di bagian yang lebih rendah dari tanah.
 * Jalan aspal selalu datar (melintas di atas sungai seperti gorong-gorong), dan area peti tetap datar agar peti tidak melayang.
 * Semua fungsi murni (tanpa acak berbasis waktu), jadi dunianya selalu sama dan bisa diuji.
 *
 * Contoh:
 * HeightAt(20f, 3f) menghasilkan -0.15f (dasar kolam terdalam), sedangkan WeightsAt(4f, 12f) menghasilkan
 * bobot aspal penuh (PureAsphalt).
 */
public static class SampleTerrainLayout
{
    // Jalan aspal: garis tengah X = RoadCenterX + RoadBendMeters * sin(Z * RoadBendFrequency).
    private const float RoadCenterX = 4f;
    private const float RoadBendMeters = 1.5f;
    private const float RoadBendFrequency = 0.06f;
    private const float RoadHalfWidth = 2.6f;
    private const float ShoulderWidth = 1.2f;

    // Sungai kering: garis tengah Z = RiverCenterZ + RiverBendMeters * sin(X * RiverBendFrequency).
    private const float RiverCenterZ = 4f;
    private const float RiverBendMeters = 1.6f;
    private const float RiverBendFrequency = 0.13f;
    private const float RiverHalfWidth = 1.7f;
    private const float RiverBankWidth = 1.0f;
    private const float PondCenterX = 20f;
    private const float PondCenterZ = 3f;
    private const float PondRadius = 3.6f;

    // Jalan setapak: garis patah melewati area peti, setengah lebar inti dan lebar tepi yang memudar.
    private const float PathHalfWidth = 0.55f;
    private const float PathEdgeWidth = 0.6f;
    private static readonly (float X, float Z)[] PathPoints = [(6.5f, 13f), (11.5f, 12.2f), (17.5f, 14f), (25f, 20f), (34f, 23f)];

    // Bercak tanah di rumput: noise skala besar (bercak 10-15 m) + skala kecil (tepi tidak bulat sempurna).
    private const float PatchFrequency = 0.075f;
    private const float DetailFrequency = 0.45f;

    // Mengisi semua titik chunk dengan tinggi dan bobot tanah dari tata letak ini.
    public static void Paint(TerrainChunkData chunk)
    {
        var baseX = chunk.ChunkX * TerrainConstants.ChunkSizeMeters;
        var baseZ = chunk.ChunkZ * TerrainConstants.ChunkSizeMeters;
        for ( var localZ = 0; localZ < TerrainConstants.VerticesPerSide; localZ++ )
        {
            for ( var localX = 0; localX < TerrainConstants.VerticesPerSide; localX++ )
            {
                var worldX = baseX + ( localX * TerrainConstants.VertexSpacingMeters );
                var worldZ = baseZ + ( localZ * TerrainConstants.VertexSpacingMeters );
                chunk.SetVertex(localX, localZ, HeightAt(worldX, worldZ), WeightsAt(worldX, worldZ));
            }
        }
    }

    /**
     * Tinggi tanah: 0 di mana-mana kecuali dasar sungai/kolam, yang turun halus (smoothstep) sampai WaterBedDepthY
     * di tengahnya. Di jalan aspal tanah dipaksa datar lagi (jalan melintas di atas sungai).
     */
    public static float HeightAt(float worldX, float worldZ)
    {
        var bed = RiverBedAmount(worldX, worldZ);
        var road = 1f - SmoothStep(RoadHalfWidth, RoadHalfWidth + ShoulderWidth, RoadDistance(worldX, worldZ));
        return TerrainConstants.GroundHeightY + ( ( TerrainConstants.WaterBedDepthY - TerrainConstants.GroundHeightY ) * bed * ( 1f - road ) );
    }

    /**
     * Bobot 4 tekstur, dihitung sebagai angka 0..1 lalu dinormalkan menjadi byte berjumlah 255:
     * mulai dari rumput + bercak tanah, lalu ditimpa jalan setapak, tepian sungai (pasir), dan jalan aspal (paling atas).
     */
    public static SplatWeights WeightsAt(float worldX, float worldZ)
    {
        var patch = ( 0.75f * ValueNoise(worldX * PatchFrequency, worldZ * PatchFrequency) ) +
                    ( 0.25f * ValueNoise(worldX * DetailFrequency + 31.7f, worldZ * DetailFrequency - 12.3f) );
        var grass = 1f;
        var dirt = SmoothStep(0.6f, 0.75f, patch) * 0.7f;
        var sand = 0f;
        var asphalt = 0f;

        // Jalan setapak: tanah yang terinjak (tanah + pasir agar lebih terang dari bercak tanah), tepinya memudar ke rumput.
        var path = 1f - SmoothStep(PathHalfWidth, PathHalfWidth + PathEdgeWidth, PathDistance(worldX, worldZ));
        dirt = MathF.Max(dirt, path * 0.55f);
        sand = MathF.Max(sand, path * 0.45f);
        grass *= 1f - ( path * 0.9f );

        // Sungai: tepian pasir bercampur tanah, dasar pasir (kerikil ditambahkan shader berdasarkan kedalaman).
        var riverDistance = RiverDistance(worldX, worldZ);
        var bank = 1f - SmoothStep(RiverHalfWidth, RiverHalfWidth + RiverBankWidth, riverDistance);
        sand = MathF.Max(sand, bank);
        dirt = MathF.Max(dirt, bank * 0.35f * ( 1f - RiverBedAmount(worldX, worldZ) ));
        grass *= 1f - bank;

        // Jalan aspal paling atas: inti aspal penuh, bahu jalan tanah + pasir.
        var roadDistance = RoadDistance(worldX, worldZ);
        var road = 1f - SmoothStep(RoadHalfWidth - 0.3f, RoadHalfWidth, roadDistance);
        var shoulder = ( 1f - SmoothStep(RoadHalfWidth, RoadHalfWidth + ShoulderWidth, roadDistance) ) * ( 1f - road );
        asphalt = road;
        var keep = 1f - road;
        grass *= keep * ( 1f - shoulder );
        dirt = ( dirt * keep ) + ( shoulder * 0.6f );
        sand = ( sand * keep ) + ( shoulder * 0.4f );

        return SplatWeights.Normalize(grass, dirt, sand, asphalt);
    }

    // 1 di tengah dasar sungai/kolam, 0 di tepi atas dasar (jari-jari 40%..100% setengah lebar sungai).
    private static float RiverBedAmount(float worldX, float worldZ) =>
        1f - SmoothStep(RiverHalfWidth * 0.4f, RiverHalfWidth, RiverDistance(worldX, worldZ));

    /**
     * Jarak ke sungai: jarak tegak ke garis tengah sungai, atau ke tepi kolam (kolam = lingkaran yang lebih lebar),
     * mana yang lebih dekat. Kolam diperlakukan seperti sungai yang melebar.
     */
    private static float RiverDistance(float worldX, float worldZ)
    {
        var centerZ = RiverCenterZ + ( RiverBendMeters * MathF.Sin(worldX * RiverBendFrequency) );
        var channel = MathF.Abs(worldZ - centerZ);
        var pondOffsetX = worldX - PondCenterX;
        var pondOffsetZ = worldZ - PondCenterZ;
        var pond = MathF.Sqrt(( pondOffsetX * pondOffsetX ) + ( pondOffsetZ * pondOffsetZ )) - PondRadius + RiverHalfWidth;
        return MathF.Max(0f, MathF.Min(channel, pond));
    }

    private static float RoadDistance(float worldX, float worldZ) =>
        MathF.Abs(worldX - ( RoadCenterX + ( RoadBendMeters * MathF.Sin(worldZ * RoadBendFrequency) ) ));

    // Jarak ke garis patah jalan setapak (segmen terdekat).
    private static float PathDistance(float worldX, float worldZ)
    {
        var nearest = float.MaxValue;
        for ( var pointIndex = 0; pointIndex + 1 < PathPoints.Length; pointIndex++ )
        {
            var (startX, startZ) = PathPoints[pointIndex];
            var (endX, endZ) = PathPoints[pointIndex + 1];
            var segmentX = endX - startX;
            var segmentZ = endZ - startZ;
            var along = Math.Clamp(( ( ( worldX - startX ) * segmentX ) + ( ( worldZ - startZ ) * segmentZ ) ) / ( ( segmentX * segmentX ) + ( segmentZ * segmentZ ) ), 0f, 1f);
            var offsetX = worldX - ( startX + ( segmentX * along ) );
            var offsetZ = worldZ - ( startZ + ( segmentZ * along ) );
            nearest = MathF.Min(nearest, MathF.Sqrt(( offsetX * offsetX ) + ( offsetZ * offsetZ )));
        }

        return nearest;
    }

    // Kurva 0..1 yang halus di kedua ujung (sama dengan smoothstep di HLSL). Internal: dipakai juga MapDefinition.
    internal static float SmoothStep(float edgeStart, float edgeEnd, float value)
    {
        var amount = Math.Clamp(( value - edgeStart ) / ( edgeEnd - edgeStart ), 0f, 1f);
        return amount * amount * ( 3f - ( 2f * amount ) );
    }

    /**
     * Noise nilai 2D (0..1) yang halus: angka acak tetap di tiap titik kisi bilangan bulat, lalu dicampur halus di antaranya.
     * Sama idenya dengan ValueNoise di TerrainSplat.fx, tetapi di CPU untuk menentukan bercak tanah.
     */
    internal static float ValueNoise(float x, float z)
    {
        var cellX = ( int )MathF.Floor(x);
        var cellZ = ( int )MathF.Floor(z);
        var fractionX = x - cellX;
        var fractionZ = z - cellZ;
        var smoothX = fractionX * fractionX * ( 3f - ( 2f * fractionX ) );
        var smoothZ = fractionZ * fractionZ * ( 3f - ( 2f * fractionZ ) );
        var bottom = Lerp(Hash(cellX, cellZ), Hash(cellX + 1, cellZ), smoothX);
        var top = Lerp(Hash(cellX, cellZ + 1), Hash(cellX + 1, cellZ + 1), smoothX);
        return Lerp(bottom, top, smoothZ);
    }

    // Angka acak tetap 0..1 untuk satu titik kisi (pengacak bilangan bulat sederhana, hasil selalu sama).
    private static float Hash(int x, int z)
    {
        var value = unchecked(( uint )( ( x * 374761393 ) + ( z * 668265263 ) ));
        value = unchecked(( value ^ ( value >> 13 ) ) * 1274126177u);
        value ^= value >> 16;
        return ( value & 0xFFFFFF ) / ( float )0xFFFFFF;
    }

    private static float Lerp(float start, float end, float amount) => start + ( ( end - start ) * amount );
}
