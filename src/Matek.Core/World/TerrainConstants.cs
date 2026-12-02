namespace Matek.Core.World;

public static class TerrainConstants
{
    public const int ChunkSizeMeters = 32;
    public const float VertexSpacingMeters = 1.0f;
    public const int VerticesPerSide = ChunkSizeMeters + 1; // 33x33 vertices per 32x32m chunk

    public const float GroundHeightY = 0.0f;
    public const float WaterBedDepthY = -0.15f;
    public const float WaterPlaneHeightY = -0.04f;

    public const float ModularGridMeters = 1.0f;
    public const float WallWidthMeters = 1.0f;
    public const float WallHeightMeters = 2.8f;
    public const float WallPlinthHeightMeters = 0.25f;
}
