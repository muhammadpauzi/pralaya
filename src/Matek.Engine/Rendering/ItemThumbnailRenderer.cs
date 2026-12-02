using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.Rendering;

/// <summary>
/// Merender model 3D rigid langsung ke RenderTarget2D untuk thumbnail inventori dan paperdoll karakter.
/// <para>
/// RenderTarget2D adalah tekstur yang bisa dijadikan tujuan gambar. Alih-alih menggambar ke back buffer
/// (layar), GPU menggambar model ke tekstur ini, lalu tekstur tersebut bisa ditampilkan dengan SpriteBatch
/// seperti gambar 2D biasa. Dengan begitu ikon item tidak perlu file PNG terpisah.
/// </para>
/// </summary>
public sealed class ItemThumbnailRenderer
{
    // Disimpan agar setiap pemanggilan render tidak perlu menerima device lagi.
    private readonly GraphicsDevice _graphicsDevice;

    /// <summary>Membuat renderer thumbnail yang terikat ke satu GraphicsDevice.</summary>
    /// <param name="graphicsDevice">Device GPU tempat render target dibuat dan model digambar.</param>
    public ItemThumbnailRenderer(GraphicsDevice graphicsDevice)
    {
        _graphicsDevice = graphicsDevice;
    }

    /// <summary>
    /// Menggambar <paramref name="model"/> ke render target persegi baru dengan kamera tetap.
    /// Memanggil ini membuat resource GPU baru, jadi panggil saat load/cache, bukan setiap frame di Draw.
    /// </summary>
    /// <param name="model">Model rigid (tanpa animasi tulang) yang memakai BasicEffect.</param>
    /// <param name="thumbnailSize">Lebar dan tinggi thumbnail dalam piksel (default 128).</param>
    /// <param name="yawRadians">Putaran model pada sumbu Y; 0.6 rad (sekitar 34 derajat) memperlihatkan sisi depan dan samping.</param>
    /// <returns>Render target berisi gambar model. Pemanggil wajib Dispose saat tidak dipakai lagi.</returns>
    public RenderTarget2D RenderModelThumbnail(Model model, int thumbnailSize = 128, float yawRadians = 0.6f)
    {
        // mipMap false: thumbnail ditampilkan di ukuran aslinya, jadi tidak perlu versi kecil.
        // SurfaceFormat.Color = RGBA 8-bit per channel (mendukung transparansi).
        // Depth24 = depth buffer 24-bit agar bagian model yang lebih dekat menutupi bagian belakangnya.
        var renderTarget = new RenderTarget2D(
            _graphicsDevice,
            thumbnailSize,
            thumbnailSize,
            mipMap: false,
            preferredFormat: SurfaceFormat.Color,
            preferredDepthFormat: DepthFormat.Depth24
        );

        // Simpan target render sebelumnya agar bisa dikembalikan setelah thumbnail selesai digambar
        // (bisa back buffer atau render target lain jika dipanggil di tengah pass lain).
        RenderTargetBinding[] previousTargets = _graphicsDevice.GetRenderTargets();
        // Mulai sekarang semua draw call masuk ke tekstur thumbnail, bukan ke layar.
        _graphicsDevice.SetRenderTarget(renderTarget);
        // Latar transparan (alpha 0) agar ikon bisa ditempel di atas panel UI apa pun.
        _graphicsDevice.Clear(Color.Transparent);

        // World: putar model di sumbu Y. View: kamera di (0, 0.7, 1.8) melihat ke (0, 0.35, 0), sedikit dari atas depan.
        // Kamera dekat (jarak ~1.8 m) cocok untuk benda kecil seukuran item yang origin-nya di dasar (aturan Blender: 1 unit = 1 m).
        Matrix worldMatrix = Matrix.CreateRotationY(yawRadians);
        Matrix viewMatrix = Matrix.CreateLookAt(new Vector3(0f, 0.7f, 1.8f), new Vector3(0f, 0.35f, 0f), Vector3.Up);
        // FOV 38 derajat, aspect ratio 1.0 (thumbnail persegi), near 0.05 m, far 20 m.
        Matrix projectionMatrix = Matrix.CreatePerspectiveFieldOfView(MathHelper.ToRadians(38f), 1.0f, 0.05f, 20f);

        // Model .glb bisa terdiri dari beberapa mesh; tiap mesh punya effect sendiri per bagian (ModelMeshPart).
        foreach ( ModelMesh mesh in model.Meshes )
        {
            // Cast ke BasicEffect: asumsi model diproses dengan effect bawaan MonoGame.
            foreach ( BasicEffect basicEffect in mesh.Effects )
            {
                // Lighting 3 lampu bawaan MonoGame agar bentuk model terlihat jelas tanpa setup lampu manual.
                basicEffect.EnableDefaultLighting();
                basicEffect.World = worldMatrix;
                basicEffect.View = viewMatrix;
                basicEffect.Projection = projectionMatrix;
            }

            // ModelMesh.Draw menggambar semua part mesh memakai effect yang baru diatur di atas.
            mesh.Draw();
        }

        // Kembalikan target sebelumnya; tanpa ini frame berikutnya akan tergambar ke thumbnail, bukan ke layar.
        _graphicsDevice.SetRenderTargets(previousTargets);
        return renderTarget;
    }
}
