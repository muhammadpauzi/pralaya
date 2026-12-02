using Matek.Core.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.Rendering;

/// <summary>
/// Mesh GPU untuk chunk medan 32m x 32m (jarak vertex 1m) yang digambar dalam 1 draw call.
/// Menyimpan bobot splat 4-channel (Grass, Dirt, Sand, Asphalt) di VertexColor RGBA.
/// </summary>
public sealed class TerrainChunkMesh : IDisposable
{
    private readonly VertexBuffer _vertexBuffer;
    private readonly IndexBuffer _indexBuffer;
    private readonly int _primitiveCount;

    public TerrainChunkMesh(GraphicsDevice graphicsDevice, TerrainChunkData chunkData)
    {
        const int verticesPerSide = TerrainConstants.VerticesPerSide;
        const int quadsPerSide = TerrainConstants.ChunkSizeMeters;

        var vertices = new VertexPositionColorTexture[verticesPerSide * verticesPerSide];
        float baseWorldX = chunkData.ChunkX * TerrainConstants.ChunkSizeMeters;
        float baseWorldZ = chunkData.ChunkZ * TerrainConstants.ChunkSizeMeters;

        for ( int localZ = 0; localZ < verticesPerSide; localZ++ )
        {
            for ( int localX = 0; localX < verticesPerSide; localX++ )
            {
                int vertexIndex = chunkData.GetVertexIndex(localX, localZ);
                float worldX = baseWorldX + ( localX * TerrainConstants.VertexSpacingMeters );
                float worldZ = baseWorldZ + ( localZ * TerrainConstants.VertexSpacingMeters );
                float heightY = chunkData.Heights[vertexIndex];
                SplatWeights splatWeights = chunkData.Weights[vertexIndex];

                vertices[vertexIndex] = new VertexPositionColorTexture(
                    new Vector3(worldX, heightY, worldZ),
                    new Color(splatWeights.Grass, splatWeights.Dirt, splatWeights.Sand, splatWeights.Asphalt),
                    new Vector2(worldX, worldZ)
                );
            }
        }

        var indices = new int[quadsPerSide * quadsPerSide * 6];
        int indexOffset = 0;
        for ( int quadZ = 0; quadZ < quadsPerSide; quadZ++ )
        {
            for ( int quadX = 0; quadX < quadsPerSide; quadX++ )
            {
                int topLeft = ( quadZ * verticesPerSide ) + quadX;
                int topRight = topLeft + 1;
                int bottomLeft = topLeft + verticesPerSide;
                int bottomRight = bottomLeft + 1;

                indices[indexOffset++] = topLeft;
                indices[indexOffset++] = topRight;
                indices[indexOffset++] = bottomLeft;

                indices[indexOffset++] = topRight;
                indices[indexOffset++] = bottomRight;
                indices[indexOffset++] = bottomLeft;
            }
        }

        _primitiveCount = quadsPerSide * quadsPerSide * 2;

        _vertexBuffer = new VertexBuffer(
            graphicsDevice,
            typeof(VertexPositionColorTexture),
            vertices.Length,
            BufferUsage.WriteOnly
        );
        _vertexBuffer.SetData(vertices);

        _indexBuffer = new IndexBuffer(
            graphicsDevice,
            IndexElementSize.ThirtyTwoBits,
            indices.Length,
            BufferUsage.WriteOnly
        );
        _indexBuffer.SetData(indices);
    }

    public void Draw(GraphicsDevice graphicsDevice, Effect effect)
    {
        graphicsDevice.SetVertexBuffer(_vertexBuffer);
        graphicsDevice.Indices = _indexBuffer;

        foreach ( EffectPass pass in effect.CurrentTechnique.Passes )
        {
            pass.Apply();
            graphicsDevice.DrawIndexedPrimitives(
                PrimitiveType.TriangleList,
                baseVertex: 0,
                startIndex: 0,
                primitiveCount: _primitiveCount
            );
        }
    }

    public void Dispose()
    {
        _vertexBuffer.Dispose();
        _indexBuffer.Dispose();
    }
}
