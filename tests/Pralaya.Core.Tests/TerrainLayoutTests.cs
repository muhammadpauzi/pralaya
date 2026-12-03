using Pralaya.Core.Simulation;
using Pralaya.Core.Survival;
using Pralaya.Core.World;

namespace Pralaya.Core.Tests;

/**
 * Pengujian tata letak tanah contoh (SampleTerrainLayout): bobot selalu berjumlah 255 (syarat shader),
 * tepi chunk bersebelahan tersambung, dan fitur penting berada di tempatnya (aspal, kolam, area peti datar).
 *
 * Kenapa dipisah: Dipisah dari MapDefinitionTests (peta JSON buatan) dan SimulationAndEntitiesTests (struktur
 * dasar TerrainChunkData 33x33) agar pengujian aturan prosedural SampleTerrainLayout berdiri sendiri.
 * Konteks: SampleTerrainLayout.Paint dipanggil saat inisialisasi chunk di SimulationWorld untuk mengecat
 * ketinggian dan bobot tekstur sebelum mesh chunk dibangun di GPU.
 */
public sealed class TerrainLayoutTests
{
    // Helper menjumlahkan keempat kanal bobot splat tekstur (Grass, Dirt, Sand, Asphalt) pada satu vertex.
    // Parameter: weights adalah SplatWeights bertipe byte (0..255) per kanal.
    private static int Total(SplatWeights weights) => weights.Grass + weights.Dirt + weights.Sand + weights.Asphalt;

    /**
     * Semua titik di semua chunk dunia: jumlah bobot tepat 255 dan tinggi tidak di bawah dasar sungai.
     * Konteks: Shader terrain membagi bobot byte dengan 255; jika jumlahnya bukan 255, pencampuran tekstur menjadi terlalu gelap/terang.
     * Contoh: Setiap vertex pada semua chunk di SimulationWorld memiliki Total == 255 dan Height di rentang [WaterBedDepthY, GroundHeightY].
     */
    [Fact]
    public void AllVertices_HaveNormalizedWeightsAndValidHeight()
    {
        var world = new SimulationWorld();
        foreach ( var chunk in world.Chunks )
        {
            for ( var vertexIndex = 0; vertexIndex < chunk.Weights.Length; vertexIndex++ )
            {
                Assert.Equal(255, Total(chunk.Weights[vertexIndex]));
                Assert.InRange(chunk.Heights[vertexIndex], TerrainConstants.WaterBedDepthY - 1e-4f, TerrainConstants.GroundHeightY + 1e-4f);
            }
        }
    }

    /**
     * Titik terakhir chunk (0, 0) dan titik pertama chunk (1, 0) adalah titik dunia yang sama, jadi isinya harus sama.
     * Konteks: Mencegah retakan (seam) atau perbedaan warna tekstur di perbatasan antar-chunk 32x32 meter.
     * Contoh: Untuk setiap localZ (0..32), vertex (32, localZ) di chunk (0, 0) sama persis dengan vertex (0, localZ) di chunk (1, 0).
     */
    [Fact]
    public void NeighborChunkEdges_Match()
    {
        var left = new TerrainChunkData(0, 0);
        var right = new TerrainChunkData(1, 0);
        SampleTerrainLayout.Paint(left);
        SampleTerrainLayout.Paint(right);

        for ( var localZ = 0; localZ < TerrainConstants.VerticesPerSide; localZ++ )
        {
            var leftIndex = left.GetVertexIndex(TerrainConstants.ChunkSizeMeters, localZ);
            var rightIndex = right.GetVertexIndex(0, localZ);
            Assert.Equal(left.Heights[leftIndex], right.Heights[rightIndex]);
            Assert.Equal(left.Weights[leftIndex], right.Weights[rightIndex]);
        }
    }

    /**
     * Tengah jalan = aspal dan datar (melintas di atas sungai); tengah kolam = dasar sungai; rumput jauh dari semuanya.
     * Konteks: Memastikan fungsi koordinat SampleTerrainLayout menempatkan fitur landmark di koordinat dunia yang diharapkan.
     * Contoh: Titik (4, 30) didominasi aspal (> 200); (4, 4) datar di GroundHeightY; (20, 3) adalah dasar kolam pasir; (-40, 60) murni rumput+tanah.
     */
    [Fact]
    public void Features_AreWhereTheLayoutPutsThem()
    {
        Assert.True(SampleTerrainLayout.WeightsAt(4f, 30f).Asphalt > 200);
        Assert.Equal(TerrainConstants.GroundHeightY, SampleTerrainLayout.HeightAt(4f, 4f), 1e-4f);
        Assert.Equal(TerrainConstants.WaterBedDepthY, SampleTerrainLayout.HeightAt(20f, 3f), 1e-4f);
        Assert.True(SampleTerrainLayout.WeightsAt(20f, 3f).Sand > 200);
        Assert.True(SampleTerrainLayout.WeightsAt(-40f, 60f).Grass + SampleTerrainLayout.WeightsAt(-40f, 60f).Dirt == 255);
    }

    /**
     * Peti berdiri di tanah datar (tidak melayang di atas cekungan sungai).
     * Konteks: Wadah dunia (Crate) berbentuk kotak datar sehingga keempat sudut petaknya wajib berada di ketinggian GroundHeightY.
     * Contoh: Untuk setiap Crate di world.Containers, keempat sudut (TileX + 0..1, TileZ + 0..1) tingginya tepat GroundHeightY.
     */
    [Fact]
    public void CrateTiles_AreFlat()
    {
        var world = new SimulationWorld();
        foreach ( var container in world.Containers.Where(container => container.Kind == WorldContainerKind.Crate) )
        {
            for ( var cornerX = 0; cornerX <= 1; cornerX++ )
            {
                for ( var cornerZ = 0; cornerZ <= 1; cornerZ++ )
                {
                    Assert.Equal(TerrainConstants.GroundHeightY, SampleTerrainLayout.HeightAt(container.TileX + cornerX, container.TileZ + cornerZ), 1e-4f);
                }
            }
        }
    }
}
