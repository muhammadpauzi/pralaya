using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Pralaya.Engine.Rendering;

/**
 * Menggambar model 3D langsung ke sebuah tekstur (RenderTarget2D) untuk dijadikan ikon item
 * di inventori atau tampilan karakter.
 * Dipisah ke kelas tersendiri agar layar UI inventori (yang murni 2D) tidak tercampur dengan
 * logika pengaturan kamera 3D, matriks proyeksi, dan RenderTarget2D. Dibuat "sealed" karena hanya
 * ada satu cara pemotretan ikon. Kelas ini tidak mengimplementasikan IDisposable karena tidak menyimpan
 * tekstur sendiri—tanggung jawab Dispose atas RenderTarget2D hasil render diserahkan ke pemanggil.
 *
 * RenderTarget2D adalah kanvas gambar di memori kartu grafis. Alih-alih menggambar ke layar,
 * kita menggambar model 3D ke kanvas ini, lalu hasilnya bisa ditampilkan dengan SpriteBatch
 * seperti gambar 2D biasa. Jadi kita tidak perlu membuat file PNG ikon satu per satu.
 */
public sealed class ItemThumbnailRenderer
{
    // Disimpan di kelas ini agar kita tidak perlu mengirim ulang GraphicsDevice setiap kali merender ikon.
    private readonly GraphicsDevice _graphicsDevice;

    // Membuat renderer ikon yang terhubung ke kartu grafis (GraphicsDevice) game.
    public ItemThumbnailRenderer(GraphicsDevice graphicsDevice)
    {
        _graphicsDevice = graphicsDevice;
    }

    /**
     * Menggambar model 3D ke kanvas tekstur persegi baru dari sudut kamera yang sudah ditentukan.
     * Karena fungsi ini membuat tekstur baru di memori GPU, panggillah saat memuat game atau
     * menyimpan cache ikon—jangan dipanggil berulang-ulang di dalam Draw() setiap frame.
     *
     * Parameter:
     * - model: model 3D kaku (tanpa animasi tulang) yang memakai BasicEffect.
     * - thumbnailSize: ukuran lebar dan tinggi ikon dalam piksel (bawaan 128x128).
     * - yawRadians: putaran model pada sumbu Y; 0.6 radian (~34 derajat) agar sisi depan dan samping terlihat.
     * Pemanggil wajib memanggil Dispose() pada hasil RenderTarget2D jika sudah tidak dipakai.
     * Contoh: RenderModelThumbnail(axeModel, 128, 0.6f) menghasilkan tekstur 128x128 berlatar transparan siap digambar SpriteBatch.
     */
    public RenderTarget2D RenderModelThumbnail(Model model, int thumbnailSize = 128, float yawRadians = 0.6f)
    {
        /**
         * Pengaturan tekstur ikon:
         * - mipMap false: ikon ditampilkan di ukuran asli, tidak perlu versi pengecilan.
         * - SurfaceFormat.Color: format warna RGBA 8-bit yang mendukung latar transparan.
         * - Depth24: penyimpan kedalaman 24-bit agar bagian depan model menutupi bagian belakangnya.
         */
        var renderTarget = new RenderTarget2D(
            _graphicsDevice,
            thumbnailSize,
            thumbnailSize,
            mipMap: false,
            preferredFormat: SurfaceFormat.Color,
            preferredDepthFormat: DepthFormat.Depth24
        );

        /**
         * Simpan tujuan gambar sebelumnya (biasanya layar utama) supaya bisa dikembalikan lagi
         * setelah kita selesai menggambar ikon.
         */
        var previousTargets = _graphicsDevice.GetRenderTargets();
        // Arahkan semua perintah gambar berikutnya ke kanvas tekstur ikon, bukan ke layar.
        _graphicsDevice.SetRenderTarget(renderTarget);
        // Bersihkan kanvas dengan warna transparan agar ikon bisa ditempel di atas panel UI mana saja.
        _graphicsDevice.Clear(Color.Transparent);

        /**
         * Atur posisi model dan kamera kecil khusus untuk memotret ikon:
         * - World: putar model sedikit agar terlihat 3D.
         * - View: kamera diletakkan di (0, 0.7, 1.8) mengarah sedikit ke bawah ke titik (0, 0.35, 0),
         *   pas untuk benda seukuran item (di Blender: 1 unit = 1 meter).
         */
        Matrix worldMatrix = Matrix.CreateRotationY(yawRadians);
        Matrix viewMatrix = Matrix.CreateLookAt(new Vector3(0f, 0.7f, 1.8f), new Vector3(0f, 0.35f, 0f), Vector3.Up);
        // Sudut pandang 38 derajat, rasio 1:1 (persegi), jarak pandang 0.05 m sampai 20 m.
        Matrix projectionMatrix = Matrix.CreatePerspectiveFieldOfView(MathHelper.ToRadians(38f), 1.0f, 0.05f, 20f);

        // Satu file model .glb bisa terdiri dari beberapa bagian mesh yang masing-masing punya shader sendiri.
        foreach ( var mesh in model.Meshes )
        {
            // Setiap bagian memakai BasicEffect bawaan MonoGame untuk mengatur posisi dan pencahayaan.
            foreach ( BasicEffect basicEffect in mesh.Effects )
            {
                // Nyalakan 3 lampu bawaan MonoGame supaya bentuk 3D item terlihat jelas tanpa atur lampu manual.
                basicEffect.EnableDefaultLighting();
                basicEffect.World = worldMatrix;
                basicEffect.View = viewMatrix;
                basicEffect.Projection = projectionMatrix;
            }

            // Gambar seluruh bagian mesh memakai pengaturan kamera dan lampu di atas.
            mesh.Draw();
        }

        // Kembalikan tujuan gambar ke layar utama; jika lupa, frame game berikutnya akan tergambar ke ikon ini.
        _graphicsDevice.SetRenderTargets(previousTargets);
        return renderTarget;
    }
}
