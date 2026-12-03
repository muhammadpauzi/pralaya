using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pralaya.Core.World;

namespace Pralaya.Engine.Rendering;

/**
 * Mesh permukaan air peta: kisi titik 1 m (sejajar titik tanah) di WaterPlaneHeightY, dibuat sekali di LoadContent.
 *
 * Kenapa dipisah dari TerrainChunkMesh: permukaan air bersifat transparan, digambar setelah semua objek padat
 * (dengan DepthRead + NonPremultiplied), dan hanya meliputi area kolam/sungai (WaterVertexBounds) alih-alih seluruh 25 chunk.
 * Tiap titik membawa kedalaman airnya (permukaan air - tinggi dasar dari MapDefinition.GroundHeightAt) di TEXCOORD0.x,
 * supaya Water.fx bisa memudarkan tepi air tepat di garis pantai. Kotak yang keempat titiknya kering dilewati.
 * Konteks: dibuat di SurvivalGame.LoadWater() jika peta punya air, digambar di DrawWater(), dan dibersihkan di UnloadContent().
 * IDisposable karena memori GPU tidak dibersihkan otomatis oleh .NET GC.
 */
public sealed class WaterMesh : IDisposable
{
    private readonly VertexBuffer _vertexBuffer;
    private readonly IndexBuffer _indexBuffer;
    private readonly int _triangleCount;

    private WaterMesh(GraphicsDevice graphicsDevice, VertexPositionTexture[] vertices, int[] indices)
    {
        _vertexBuffer = new VertexBuffer(graphicsDevice, typeof(VertexPositionTexture), vertices.Length, BufferUsage.WriteOnly);
        _vertexBuffer.SetData(vertices);
        _indexBuffer = new IndexBuffer(graphicsDevice, IndexElementSize.ThirtyTwoBits, indices.Length, BufferUsage.WriteOnly);
        _indexBuffer.SetData(indices);
        _triangleCount = indices.Length / 3;
    }

    /**
     * Membangun mesh permukaan air dari batas area berair pada MapDefinition; mengembalikan null jika peta tidak punya air.
     * Parameter:
     * - graphicsDevice: perangkat GPU untuk mengunggah VertexBuffer dan IndexBuffer sekali saat LoadContent.
     * - map: definisi peta dari Pralaya.Core yang menyediakan WaterVertexBounds dan GroundHeightAt(x, z).
     * Contoh: jika WaterPlaneHeightY = -0.15 m dan GroundHeightAt(10, 14) = -0.85 m, titik itu menyimpan kedalaman 0.70 m di TEXCOORD0.x.
     */
    public static WaterMesh? Create(GraphicsDevice graphicsDevice, MapDefinition map)
    {
        if ( map.WaterVertexBounds is not { } bounds )
        {
            return null;
        }

        var columns = bounds.MaxX - bounds.MinX + 1;
        var rows = bounds.MaxZ - bounds.MinZ + 1;
        var vertices = new VertexPositionTexture[columns * rows];
        var depths = new float[vertices.Length];
        for ( var row = 0; row < rows; row++ )
        {
            for ( var column = 0; column < columns; column++ )
            {
                var vertexX = bounds.MinX + column;
                var vertexZ = bounds.MinZ + row;
                var vertexIndex = ( row * columns ) + column;
                depths[vertexIndex] = TerrainConstants.WaterPlaneHeightY - map.GroundHeightAt(vertexX, vertexZ);
                vertices[vertexIndex] = new VertexPositionTexture(
                    new Vector3(vertexX, TerrainConstants.WaterPlaneHeightY, vertexZ),
                    new Vector2(depths[vertexIndex], 0f));
            }
        }

        var indices = new List<int>(( columns - 1 ) * ( rows - 1 ) * 6);
        for ( var row = 0; row + 1 < rows; row++ )
        {
            for ( var column = 0; column + 1 < columns; column++ )
            {
                // Urutan sudut sama dengan TerrainChunkMesh (sisi atas menghadap kamera saat CullCounterClockwise).
                var topLeft = ( row * columns ) + column;
                var topRight = topLeft + 1;
                var bottomLeft = topLeft + columns;
                var bottomRight = bottomLeft + 1;
                if ( MathF.Max(MathF.Max(depths[topLeft], depths[topRight]), MathF.Max(depths[bottomLeft], depths[bottomRight])) <= 0f )
                {
                    continue;
                }

                indices.AddRange([topLeft, topRight, bottomLeft, topRight, bottomRight, bottomLeft]);
            }
        }

        return indices.Count == 0 ? null : new WaterMesh(graphicsDevice, vertices, indices.ToArray());
    }

    /**
     * Menggambar seluruh permukaan air sekaligus dengan WaterEffect yang sudah diatur (SetFrame).
     * Parameter graphicsDevice dan effect dikirim dari SurvivalGame.DrawWater(), yang juga mengatur BlendState.NonPremultiplied
     * dan DepthStencilState.DepthRead sebelum memanggil method ini.
     */
    public void Draw(GraphicsDevice graphicsDevice, Effect effect)
    {
        graphicsDevice.SetVertexBuffer(_vertexBuffer);
        graphicsDevice.Indices = _indexBuffer;
        foreach ( var pass in effect.CurrentTechnique.Passes )
        {
            pass.Apply();
            graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, _triangleCount);
        }
    }

    public void Dispose()
    {
        _vertexBuffer.Dispose();
        _indexBuffer.Dispose();
    }
}
