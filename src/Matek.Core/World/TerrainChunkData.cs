namespace Matek.Core.World;

/// <summary>
/// Bobot splatting 4-channel yang dipetakan ke VertexColor RGBA:
/// R = Grass, G = Dirt, B = Sand, A = Asphalt.
/// </summary>
public readonly record struct SplatWeights(byte Grass, byte Dirt, byte Sand, byte Asphalt)
{
    public static SplatWeights PureGrass => new(255, 0, 0, 0);
    public static SplatWeights PureDirt => new(0, 255, 0, 0);
    public static SplatWeights PureSand => new(0, 0, 255, 0);
    public static SplatWeights PureAsphalt => new(0, 0, 0, 255);
}

/// <summary>
/// Representasi data murni chunk medan 32m x 32m (jarak vertex 1m) untuk 1 draw call per chunk.
/// </summary>
public sealed class TerrainChunkData
{
    public int ChunkX { get; }
    public int ChunkZ { get; }

    public readonly float[] Heights;
    public readonly SplatWeights[] Weights;

    public TerrainChunkData(int chunkX, int chunkZ)
    {
        ChunkX = chunkX;
        ChunkZ = chunkZ;
        int vertexCount = TerrainConstants.VerticesPerSide * TerrainConstants.VerticesPerSide;
        Heights = new float[vertexCount];
        Weights = new SplatWeights[vertexCount];

        Array.Fill(Heights, TerrainConstants.GroundHeightY);
        Array.Fill(Weights, SplatWeights.PureGrass);
    }

    public int GetVertexIndex(int localX, int localZ) =>
        ( localZ * TerrainConstants.VerticesPerSide ) + localX;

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
    public void CarveWaterBasin(int centerX, int centerZ, float radiusMeters)
    {
        float radiusSquared = radiusMeters * radiusMeters;
        float bankRadiusSquared = ( radiusMeters + 2.0f ) * ( radiusMeters + 2.0f );

        for ( int localZ = 0; localZ < TerrainConstants.VerticesPerSide; localZ++ )
        {
            for ( int localX = 0; localX < TerrainConstants.VerticesPerSide; localX++ )
            {
                float deltaX = localX - centerX;
                float deltaZ = localZ - centerZ;
                float distanceSquared = ( deltaX * deltaX ) + ( deltaZ * deltaZ );

                if ( distanceSquared <= radiusSquared )
                {
                    SetVertex(localX, localZ, TerrainConstants.WaterBedDepthY, SplatWeights.PureSand);
                }
                else if ( distanceSquared <= bankRadiusSquared )
                {
                    SetVertex(localX, localZ, TerrainConstants.GroundHeightY, new SplatWeights(80, 120, 55, 0));
                }
            }
        }
    }
}
