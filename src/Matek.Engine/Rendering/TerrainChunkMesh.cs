using Matek.Core.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.Rendering;

/// <summary>
/// Mesh GPU untuk chunk medan 32m x 32m (jarak vertex 1m) yang digambar dalam 1 draw call.
/// Menyimpan bobot splat 4-channel (Grass, Dirt, Sand, Asphalt) di VertexColor RGBA.
/// <para>
/// Data chunk (tinggi &amp; bobot) berasal dari Matek.Core di CPU. Kelas ini mengunggahnya sekali
/// ke GPU sebagai vertex buffer (titik-titik) dan index buffer (urutan titik pembentuk segitiga).
/// Index buffer membuat vertex yang dipakai bersama oleh beberapa segitiga cukup disimpan sekali.
/// </para>
/// <para>
/// Mengimplementasikan <see cref="IDisposable"/> karena buffer GPU tidak dibersihkan oleh garbage collector.
/// </para>
/// </summary>
public sealed class TerrainChunkMesh : IDisposable
{
    // Buffer di memori GPU. readonly: dibuat sekali di constructor, tidak diganti lagi.
    private readonly VertexBuffer _vertexBuffer;
    private readonly IndexBuffer _indexBuffer;
    // Jumlah segitiga yang akan digambar (dibutuhkan DrawIndexedPrimitives).
    private readonly int _primitiveCount;

    /// <summary>
    /// Membangun grid vertex dan index dari data chunk, lalu mengunggahnya ke GPU.
    /// Alokasi array di sini aman karena hanya terjadi sekali saat load, bukan di Update/Draw.
    /// </summary>
    /// <param name="graphicsDevice">Device GPU tempat buffer dibuat.</param>
    /// <param name="chunkData">Data tinggi dan bobot splat chunk dari simulasi.</param>
    public TerrainChunkMesh(GraphicsDevice graphicsDevice, TerrainChunkData chunkData)
    {
        // 32 kotak (quad) per sisi butuh 33 vertex per sisi (pagar 32 ruas punya 33 tiang).
        const int verticesPerSide = TerrainConstants.VerticesPerSide;
        const int quadsPerSide = TerrainConstants.ChunkSizeMeters;

        // VertexPositionColorTexture = format vertex bawaan MonoGame: posisi 3D + warna RGBA + koordinat UV.
        var vertices = new VertexPositionColorTexture[verticesPerSide * verticesPerSide];
        // Offset dunia chunk: chunk (1, 0) dimulai di X = 32 m, dst.
        float baseWorldX = chunkData.ChunkX * TerrainConstants.ChunkSizeMeters;
        float baseWorldZ = chunkData.ChunkZ * TerrainConstants.ChunkSizeMeters;

        // Loop baris (Z) di luar dan kolom (X) di dalam, mengikuti urutan memori row-major.
        for ( int localZ = 0; localZ < verticesPerSide; localZ++ )
        {
            for ( int localX = 0; localX < verticesPerSide; localX++ )
            {
                // Index 1D dari koordinat 2D grid; memakai helper Core agar rumusnya sama dengan penyimpanan data.
                int vertexIndex = chunkData.GetVertexIndex(localX, localZ);
                float worldX = baseWorldX + ( localX * TerrainConstants.VertexSpacingMeters );
                float worldZ = baseWorldZ + ( localZ * TerrainConstants.VertexSpacingMeters );
                // Y = tinggi medan (sumbu atas di MonoGame adalah Y).
                float heightY = chunkData.Heights[vertexIndex];
                SplatWeights splatWeights = chunkData.Weights[vertexIndex];

                // Warna vertex dipakai ulang sebagai wadah data: R=Grass, G=Dirt, B=Sand, A=Asphalt.
                // Shader splat membaca bobot ini untuk mencampur 4 tekstur. GPU menginterpolasinya antar vertex sehingga transisi halus.
                // UV = koordinat dunia dalam meter, sehingga tekstur menyambung mulus antar chunk tanpa jahitan.
                vertices[vertexIndex] = new VertexPositionColorTexture(
                    new Vector3(worldX, heightY, worldZ),
                    new Color(splatWeights.Grass, splatWeights.Dirt, splatWeights.Sand, splatWeights.Asphalt),
                    new Vector2(worldX, worldZ)
                );
            }
        }

        // Setiap quad = 2 segitiga x 3 index = 6 index.
        var indices = new int[quadsPerSide * quadsPerSide * 6];
        // Posisi tulis berikutnya di array indices.
        int indexOffset = 0;
        for ( int quadZ = 0; quadZ < quadsPerSide; quadZ++ )
        {
            for ( int quadX = 0; quadX < quadsPerSide; quadX++ )
            {
                // Empat sudut quad. Satu baris ke bawah = tambah verticesPerSide di array row-major.
                int topLeft = ( quadZ * verticesPerSide ) + quadX;
                int topRight = topLeft + 1;
                int bottomLeft = topLeft + verticesPerSide;
                int bottomRight = bottomLeft + 1;

                // Segitiga 1: topLeft -> topRight -> bottomLeft.
                // indexOffset++ (post-increment): tulis di posisi sekarang, lalu maju satu.
                // Urutan (winding) kedua segitiga dibuat sama, karena backface culling (CullCounterClockwise) memakai urutan ini untuk menentukan sisi depan/belakang.
                indices[indexOffset++] = topLeft;
                indices[indexOffset++] = topRight;
                indices[indexOffset++] = bottomLeft;

                // Segitiga 2: topRight -> bottomRight -> bottomLeft, dengan winding yang sama.
                indices[indexOffset++] = topRight;
                indices[indexOffset++] = bottomRight;
                indices[indexOffset++] = bottomLeft;
            }
        }

        // 32 x 32 quad x 2 segitiga = 2048 segitiga.
        _primitiveCount = quadsPerSide * quadsPerSide * 2;

        // WriteOnly: CPU hanya menulis, tidak membaca balik, sehingga driver bebas menaruh buffer di memori GPU tercepat.
        _vertexBuffer = new VertexBuffer(
            graphicsDevice,
            typeof(VertexPositionColorTexture),
            vertices.Length,
            BufferUsage.WriteOnly
        );
        // Salin data vertex dari RAM ke GPU. Setelah ini array lokal boleh dibuang GC.
        _vertexBuffer.SetData(vertices);

        // ThirtyTwoBits karena array indices bertipe int. 33x33 = 1089 vertex sebenarnya muat di 16-bit (maks 65535).
        _indexBuffer = new IndexBuffer(
            graphicsDevice,
            IndexElementSize.ThirtyTwoBits,
            indices.Length,
            BufferUsage.WriteOnly
        );
        _indexBuffer.SetData(indices);
    }

    /// <summary>
    /// Menggambar seluruh chunk dalam satu draw call per pass effect.
    /// Matriks World/View/Projection harus sudah di-set di effect sebelum method ini dipanggil.
    /// </summary>
    /// <param name="graphicsDevice">Device GPU yang dipakai menggambar.</param>
    /// <param name="effect">Shader (misal BasicEffect atau TerrainSplat) yang menentukan cara piksel diwarnai.</param>
    public void Draw(GraphicsDevice graphicsDevice, Effect effect)
    {
        // Ikat buffer ke device: draw call berikutnya membaca vertex/index dari sini.
        graphicsDevice.SetVertexBuffer(_vertexBuffer);
        graphicsDevice.Indices = _indexBuffer;

        // Satu technique bisa punya beberapa pass (misal render multi-tahap); umumnya hanya satu.
        foreach ( EffectPass pass in effect.CurrentTechnique.Passes )
        {
            // Apply mengirim shader dan parameter (matriks, tekstur) ke GPU sebelum menggambar.
            pass.Apply();
            // TriangleList: setiap 3 index = 1 segitiga terpisah. Named argument memperjelas arti tiap angka 0.
            graphicsDevice.DrawIndexedPrimitives(
                PrimitiveType.TriangleList,
                baseVertex: 0,
                startIndex: 0,
                primitiveCount: _primitiveCount
            );
        }
    }

    /// <summary>Melepas vertex buffer dan index buffer dari memori GPU.</summary>
    public void Dispose()
    {
        _vertexBuffer.Dispose();
        _indexBuffer.Dispose();
    }
}
