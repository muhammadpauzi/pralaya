using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Pralaya.Engine.Rendering;

/**
 * Mesh statis dari file .glb di memori GPU (VertexBuffer + IndexBuffer), dibuat sekali di LoadContent.
 *
 * Kenapa dipisah dari GlbModelLoader: GlbModelLoader murni membaca data biner/JSON di CPU tanpa butuh GraphicsDevice,
 * sedangkan StaticGlbMesh mengurus unggah data ke VRAM dan pelepasan memorinya (IDisposable).
 * Konteks: dibuat di SurvivalGame.LoadEntityModel() dan LoadMapModels(), digambar berulang kali tiap frame lewat
 * LitModelEffect.Draw() di DrawEntities(), DrawWorldContainers(), dan DrawMapModels(), lalu dibersihkan di UnloadContent().
 * Satu instance bisa digambar berkali-kali per frame di posisi berbeda (mis. semua entitas memakai dummy_person.glb),
 * karena posisi dan warna dikirim lewat effect, bukan disimpan di mesh.
 */
public sealed class StaticGlbMesh : IDisposable
{
    private readonly VertexBuffer _vertexBuffer;
    private readonly IndexBuffer _indexBuffer;
    private readonly int _triangleCount;

    /**
     * Mengunggah array titik dan indeks hasil GlbModelLoader ke VertexBuffer dan IndexBuffer di GPU.
     * Parameter graphicsDevice dipakai untuk alokasi VRAM, sedangkan meshData berisi titik/indeks di CPU.
     */
    public StaticGlbMesh(GraphicsDevice graphicsDevice, GlbMeshData meshData)
    {
        _vertexBuffer = new VertexBuffer(graphicsDevice, ModelVertex.Declaration, meshData.Vertices.Length, BufferUsage.WriteOnly);
        _vertexBuffer.SetData(meshData.Vertices);
        // Indeks 32-bit agar model besar (lebih dari 65.535 titik) tetap aman; ukuran ekstra tidak berarti untuk model kecil.
        _indexBuffer = new IndexBuffer(graphicsDevice, IndexElementSize.ThirtyTwoBits, meshData.Indices.Length, BufferUsage.WriteOnly);
        _indexBuffer.SetData(meshData.Indices);
        _triangleCount = meshData.Indices.Length / 3;
    }

    /**
     * Membaca .glb dari folder game melalui TitleContainer agar cara membuka file seragam di semua platform MonoGame.
     * Parameter assetPath relatif terhadap folder aplikasi.
     * Contoh: StaticGlbMesh.Load(GraphicsDevice, "Content/Models/Characters/dummy_person.glb").
     */
    public static StaticGlbMesh Load(GraphicsDevice graphicsDevice, string assetPath)
    {
        using var stream = TitleContainer.OpenStream(assetPath);
        return new StaticGlbMesh(graphicsDevice, GlbModelLoader.Load(stream));
    }

    /**
     * Kotak 1 x 1 x 1 m berwarna polos dengan normal per sisi, alas di Y = 0 (X dan Z dari -0.5 sampai 0.5), dibuat dari kode.
     * Dipakai peti dan tumpukan barang agar ikut diterangi siang-malam dan tertutup kabut seperti model .glb.
     * Urutan sudut tiap sisi sama dengan CubeMesh (searah jarum jam dilihat dari luar, sesuai CullCounterClockwise).
     * Contoh: CreateBox(GraphicsDevice, new Color(150, 112, 72)) membuat cetakan peti coklat yang siap diskalakan di DrawWorldContainers.
     */
    public static StaticGlbMesh CreateBox(GraphicsDevice graphicsDevice, Color color)
    {
        Vector3[] normals = [Vector3.Up, Vector3.Down, Vector3.Right, Vector3.Left, Vector3.Backward, Vector3.Forward];
        Vector3[] ups = [Vector3.Forward, Vector3.Backward, Vector3.Up, Vector3.Up, Vector3.Up, Vector3.Up];
        var vertices = new ModelVertex[normals.Length * 4];
        var indices = new int[normals.Length * 6];
        for ( var faceIndex = 0; faceIndex < normals.Length; faceIndex++ )
        {
            var normal = normals[faceIndex];
            var up = ups[faceIndex];
            var right = Vector3.Cross(up, normal);
            // Pusat kotak di (0, 0.5, 0) supaya alasnya tepat di tanah.
            var faceCenter = ( normal * 0.5f ) + new Vector3(0f, 0.5f, 0f);
            var firstVertex = faceIndex * 4;
            vertices[firstVertex + 0] = new ModelVertex(faceCenter + ( ( -right - up ) * 0.5f ), normal, color, Vector2.Zero);
            vertices[firstVertex + 1] = new ModelVertex(faceCenter + ( ( right - up ) * 0.5f ), normal, color, Vector2.UnitX);
            vertices[firstVertex + 2] = new ModelVertex(faceCenter + ( ( right + up ) * 0.5f ), normal, color, Vector2.One);
            vertices[firstVertex + 3] = new ModelVertex(faceCenter + ( ( -right + up ) * 0.5f ), normal, color, Vector2.UnitY);
            var firstIndex = faceIndex * 6;
            indices[firstIndex + 0] = firstVertex + 0;
            indices[firstIndex + 1] = firstVertex + 2;
            indices[firstIndex + 2] = firstVertex + 1;
            indices[firstIndex + 3] = firstVertex + 0;
            indices[firstIndex + 4] = firstVertex + 3;
            indices[firstIndex + 5] = firstVertex + 2;
        }

        return new StaticGlbMesh(graphicsDevice, new GlbMeshData(vertices, indices));
    }

    /**
     * Menggambar seluruh segitiga mesh dengan effect yang matriks World/View/Projection dan tint-nya sudah diatur pemanggil.
     * Parameter graphicsDevice dan effect dikirim dari luar (biasanya LitModelEffect.Draw) agar satu mesh bisa digambar
     * berulang kali di berbagai posisi dalam satu frame.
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
