using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pralaya.Core.World;

namespace Pralaya.Engine.Rendering;

/**
 * Bentuk 3D (mesh) di kartu grafis untuk satu petak tanah (chunk) berukuran 32m x 32m
 * dengan jarak antar titik 1m, yang bisa digambar sekaligus dalam satu perintah gambar.
 *
 * Data ketinggian dan campuran tekstur (Rumput, Tanah, Pasir, Aspal) berasal dari Pralaya.Core
 * di CPU. Kelas ini mengirimkannya sekali ke memori GPU sebagai:
 * - VertexBuffer: daftar titik-titik sudut permukaan tanah.
 * - IndexBuffer: daftar urutan nomor titik untuk merangkai segitiga (titik yang dipakai
 *   bersama beberapa segitiga cukup disimpan sekali).
 *
 * Mengimplementasikan IDisposable karena memori kartu grafis harus dibersihkan manual saat selesai.
 */
public sealed class TerrainChunkMesh : IDisposable
{
    // Penyimpanan titik dan urutan segitiga di memori GPU; dibuat sekali dan tidak diganti-ganti lagi.
    private readonly VertexBuffer _vertexBuffer;
    private readonly IndexBuffer _indexBuffer;
    // Jumlah total segitiga yang akan digambar oleh GPU.
    private readonly int _primitiveCount;

    /**
     * Menyusun titik-titik dan segitiga dari data tanah, lalu mengunggahnya ke memori kartu grafis.
     * Pembuatan array di sini aman karena hanya dijalankan sekali saat memuat petak tanah,
     * bukan di dalam loop Update/Draw.
     *
     * Parameter:
     * - graphicsDevice: perangkat GPU yang diperlukan untuk membuat VertexBuffer dan IndexBuffer.
     * - chunkData: data mentah ketinggian dan bobot tekstur dari Pralaya.Core; dipisahkan agar Core tetap murni CPU
     *   dan kelas ini bertindak sebagai penerjemah ke bentuk GPU.
     */
    public TerrainChunkMesh(GraphicsDevice graphicsDevice, TerrainChunkData chunkData)
    {
        // 32 kotak per sisi membutuhkan 33 titik per sisi (seperti pagar 32 ruas punya 33 tiang).
        const int verticesPerSide = TerrainConstants.VerticesPerSide;
        const int quadsPerSide = TerrainConstants.ChunkSizeMeters;

        // Format titik bawaan MonoGame yang menyimpan posisi 3D, warna RGBA, dan koordinat tekstur (UV).
        var vertices = new VertexPositionColorTexture[verticesPerSide * verticesPerSide];
        // Posisi awal petak tanah di dunia: misalnya chunk (1, 0) dimulai dari X = 32 meter.
        float baseWorldX = chunkData.ChunkX * TerrainConstants.ChunkSizeMeters;
        float baseWorldZ = chunkData.ChunkZ * TerrainConstants.ChunkSizeMeters;

        // Telusuri baris (Z) terlebih dahulu lalu kolom (X), sesuai urutan penyimpanan data di array.
        for ( var localZ = 0; localZ < verticesPerSide; localZ++ )
        {
            for ( var localX = 0; localX < verticesPerSide; localX++ )
            {
                // Ubah koordinat 2D menjadi indeks 1D memakai rumus yang sama dengan penyimpanan di Core.
                var vertexIndex = chunkData.GetVertexIndex(localX, localZ);
                var worldX = baseWorldX + ( localX * TerrainConstants.VertexSpacingMeters );
                var worldZ = baseWorldZ + ( localZ * TerrainConstants.VertexSpacingMeters );
                // Di MonoGame, sumbu Y adalah arah ke atas (ketinggian tanah).
                var heightY = chunkData.Heights[vertexIndex];
                var splatWeights = chunkData.Weights[vertexIndex];

                /**
                 * Warna titik dipakai untuk menitipkan bobot campuran 4 jenis tanah:
                 * R = Rumput, G = Tanah, B = Pasir, A = Aspal.
                 * GPU otomatis mencampur nilai warna di antara titik-titik sehingga peralihan tanah mulus.
                 * Koordinat tekstur (UV) memakai posisi dunia dalam meter agar tekstur tersambung rapi antar petak.
                 */
                vertices[vertexIndex] = new VertexPositionColorTexture(
                    new Vector3(worldX, heightY, worldZ),
                    new Color(splatWeights.Grass, splatWeights.Dirt, splatWeights.Sand, splatWeights.Asphalt),
                    new Vector2(worldX, worldZ)
                );
            }
        }

        // Setiap kotak (quad) terdiri dari 2 segitiga, dan tiap segitiga butuh 3 indeks (total 6 indeks per kotak).
        var indices = new int[quadsPerSide * quadsPerSide * 6];
        // Penunjuk posisi penulisan berikutnya di dalam array indices.
        var indexOffset = 0;
        for ( var quadZ = 0; quadZ < quadsPerSide; quadZ++ )
        {
            for ( var quadX = 0; quadX < quadsPerSide; quadX++ )
            {
                // Hitung nomor indeks keempat sudut kotak; turun satu baris berarti melompat sebanyak verticesPerSide.
                var topLeft = ( quadZ * verticesPerSide ) + quadX;
                var topRight = topLeft + 1;
                var bottomLeft = topLeft + verticesPerSide;
                var bottomRight = bottomLeft + 1;

                /**
                 * Rangkai dua segitiga untuk satu kotak dengan arah putaran sudut yang seragam.
                 * GPU memakai arah putaran ini untuk membedakan mana sisi atas tanah dan mana sisi bawahnya.
                 * Tanda "++" di indexOffset++ mengisi slot sekarang lalu menggeser penunjuk ke slot berikutnya.
                 */
                indices[indexOffset++] = topLeft;
                indices[indexOffset++] = topRight;
                indices[indexOffset++] = bottomLeft;

                // Segitiga kedua dengan arah putaran yang sama agar tidak tersembunyi oleh GPU.
                indices[indexOffset++] = topRight;
                indices[indexOffset++] = bottomRight;
                indices[indexOffset++] = bottomLeft;
            }
        }

        // 32 x 32 kotak dikali 2 segitiga = 2048 segitiga.
        _primitiveCount = quadsPerSide * quadsPerSide * 2;

        // BufferUsage.WriteOnly memberi tahu GPU bahwa CPU hanya menulis data ke sini, sehingga GPU bisa menaruhnya di memori tercepat.
        _vertexBuffer = new VertexBuffer(
            graphicsDevice,
            typeof(VertexPositionColorTexture),
            vertices.Length,
            BufferUsage.WriteOnly
        );
        // Salin data titik dari RAM ke memori GPU; setelah ini array lokal boleh dibersihkan.
        _vertexBuffer.SetData(vertices);

        // Memakai ukuran 32-bit karena array indices bertipe int (sebenarnya 1089 titik masih muat di 16-bit).
        _indexBuffer = new IndexBuffer(
            graphicsDevice,
            IndexElementSize.ThirtyTwoBits,
            indices.Length,
            BufferUsage.WriteOnly
        );
        _indexBuffer.SetData(indices);
    }

    /**
     * Menggambar seluruh petak tanah sekaligus dalam satu perintah gambar per tahap shader.
     * Matriks World, View, dan Projection pada effect harus sudah diatur sebelum memanggil ini.
     * Parameter effect dikirim dari luar agar shader tanah mudah diganti (misal dari BasicEffect ke shader
     * splatting custom) tanpa perlu mengubah kelas mesh ini.
     * Contoh: dipanggil 25 kali dalam loop for di SurvivalGame.DrawWorld() untuk menggambar petak dunia 5x5 chunk.
     */
    public void Draw(GraphicsDevice graphicsDevice, Effect effect)
    {
        // Pasang buffer titik dan indeks ke kartu grafis agar perintah gambar berikutnya memakai data ini.
        graphicsDevice.SetVertexBuffer(_vertexBuffer);
        graphicsDevice.Indices = _indexBuffer;

        // Satu shader bisa punya beberapa tahap gambar (pass), meski umumnya hanya satu.
        foreach ( var pass in effect.CurrentTechnique.Passes )
        {
            // Kirim program shader beserta semua pengaturannya ke GPU sebelum menggambar.
            pass.Apply();
            // Gambar daftar segitiga; label parameter (baseVertex:, dll.) memperjelas arti angka 0.
            graphicsDevice.DrawIndexedPrimitives(
                PrimitiveType.TriangleList,
                baseVertex: 0,
                startIndex: 0,
                primitiveCount: _primitiveCount
            );
        }
    }

    // Melepas memori vertex buffer dan index buffer dari kartu grafis saat chunk dibongkar atau game ditutup agar VRAM tidak bocor.
    public void Dispose()
    {
        _vertexBuffer.Dispose();
        _indexBuffer.Dispose();
    }
}
