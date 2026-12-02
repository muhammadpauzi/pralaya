using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.Rendering;

/**
 * Cetakan kubus 3D ukuran 1x1x1 meter (dari -0.5 sampai +0.5 di setiap arah) yang dibuat
 * langsung lewat kode, tanpa perlu file model dari Blender.
 * Dipakai sebagai bentuk sementara untuk karakter: ukuran dan posisinya nanti tinggal
 * diatur ulang saat kubus ini digambar ke layar.
 *
 * Setiap sisi punya 4 titik sudut sendiri (total 24 titik, bukan 8) supaya warna tiap sisi
 * tidak tercampur di bagian sudut. Warna sisi juga dibuat lebih terang atau lebih gelap
 * tergantung arahnya sebagai "pencahayaan tiruan", karena mode gambar sederhana ini belum
 * menghitung cahaya sungguhan.
 */
public sealed class CubeMesh : IDisposable
{
    private const int FaceCount = 6;
    private const int VerticesPerFace = 4;
    private const int IndicesPerFace = 6;

    private readonly VertexBuffer _vertexBuffer;
    private readonly IndexBuffer _indexBuffer;

    public CubeMesh(GraphicsDevice graphicsDevice, Color baseColor)
    {
        /**
         * Setiap sisi ditentukan oleh arah menghadapnya (keluar dari kubus), arah "atas" di sisi itu,
         * dan tingkat kecerahan warnanya: sisi atas paling terang, sisi bawah paling gelap.
         */
        (Vector3 Normal, Vector3 Up, float Brightness)[] faces =
        [
            (Vector3.UnitY, -Vector3.UnitZ, 1.00f),
            (-Vector3.UnitY, Vector3.UnitZ, 0.45f),
            (Vector3.UnitX, Vector3.UnitY, 0.80f),
            (-Vector3.UnitX, Vector3.UnitY, 0.80f),
            (Vector3.UnitZ, Vector3.UnitY, 0.65f),
            (-Vector3.UnitZ, Vector3.UnitY, 0.65f)
        ];

        var vertices = new VertexPositionColor[FaceCount * VerticesPerFace];
        var indices = new short[FaceCount * IndicesPerFace];

        for ( int faceIndex = 0; faceIndex < FaceCount; faceIndex++ )
        {
            (Vector3 normal, Vector3 up, float brightness) = faces[faceIndex];

            /**
             * Cari arah "kanan" dari sisi ini memakai perkalian silang (Cross).
             * Arah kanan dan atas ini dipakai untuk menempatkan 4 titik sudut sisi kubus.
             */
            Vector3 right = Vector3.Cross(up, normal);
            Vector3 faceCenter = normal * 0.5f;
            Color faceColor = new Color(baseColor.ToVector3() * brightness);

            int firstVertex = faceIndex * VerticesPerFace;
            vertices[firstVertex + 0] = new VertexPositionColor(faceCenter + ( ( -right - up ) * 0.5f ), faceColor);
            vertices[firstVertex + 1] = new VertexPositionColor(faceCenter + ( ( right - up ) * 0.5f ), faceColor);
            vertices[firstVertex + 2] = new VertexPositionColor(faceCenter + ( ( right + up ) * 0.5f ), faceColor);
            vertices[firstVertex + 3] = new VertexPositionColor(faceCenter + ( ( -right + up ) * 0.5f ), faceColor);

            /**
             * Kartu grafis menggambar kotak dari 2 segitiga. Urutan nomor titik (0-2-1 dan 0-3-2)
             * dibuat searah jarum jam saat dilihat dari luar, supaya kartu grafis tahu sisi ini
             * menghadap ke luar dan tidak menyembunyikannya sebagai sisi belakang.
             */
            int firstIndex = faceIndex * IndicesPerFace;
            indices[firstIndex + 0] = ( short )( firstVertex + 0 );
            indices[firstIndex + 1] = ( short )( firstVertex + 2 );
            indices[firstIndex + 2] = ( short )( firstVertex + 1 );
            indices[firstIndex + 3] = ( short )( firstVertex + 0 );
            indices[firstIndex + 4] = ( short )( firstVertex + 3 );
            indices[firstIndex + 5] = ( short )( firstVertex + 2 );
        }

        // Data diunggah ke GPU sekali di sini; tiap frame cukup diikat (bind) lalu digambar
        _vertexBuffer = new VertexBuffer(graphicsDevice, typeof(VertexPositionColor), vertices.Length, BufferUsage.WriteOnly);
        _vertexBuffer.SetData(vertices);

        // 36 index muat di 16-bit (short), lebih hemat memori dibanding 32-bit
        _indexBuffer = new IndexBuffer(graphicsDevice, IndexElementSize.SixteenBits, indices.Length, BufferUsage.WriteOnly);
        _indexBuffer.SetData(indices);
    }

    // Menggambar kubus ke layar memakai efek pewarnaan yang posisi dan kameranya sudah diatur pemanggil.
    public void Draw(GraphicsDevice graphicsDevice, Effect effect)
    {
        graphicsDevice.SetVertexBuffer(_vertexBuffer);
        graphicsDevice.Indices = _indexBuffer;

        foreach ( EffectPass pass in effect.CurrentTechnique.Passes )
        {
            pass.Apply();
            // 6 sisi x 2 segitiga = 12 segitiga
            graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, FaceCount * 2);
        }
    }

    public void Dispose()
    {
        _vertexBuffer.Dispose();
        _indexBuffer.Dispose();
    }
}
