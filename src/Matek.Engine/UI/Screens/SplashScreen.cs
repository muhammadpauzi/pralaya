using Matek.Core.UI;
using Matek.Engine.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI.Screens;

/**
 * Layar pembuka logo sederhana: latar hitam pekat dengan teks logo putih tepat di tengah layar.
 * Kelas ini hanya mengurus tampilan dan input pemain. Hitungan waktu muncul perlahan, tahan,
 * dan menghilang perlahan ada di SplashScreenState (Matek.Core) supaya mudah diuji tanpa kartu grafis.
 */
public sealed class SplashScreen
{
    /**
     * Pengatur waktu layar pembuka: 0.6 detik muncul perlahan, 2.0 detik tampil penuh, 0.6 detik menghilang.
     * Dibuat hanya-baca (get-only) agar objek pengatur waktunya tidak bisa diganti dari luar kelas.
     */
    public SplashScreenState State { get; } = new(fadeInSeconds: 0.6f, holdSeconds: 2.0f, fadeOutSeconds: 0.6f);
    // Teks logo yang ditampilkan di tengah layar.
    public string LogoText { get; set; } = "MATEK";
    /**
     * Ukuran skala gambar teks: 1.0 berarti ukuran asli font. Lebih baik memakai font berukuran besar
     * dengan skala 1 daripada memperbesar font kecil karena hasilnya akan terlihat pecah atau buram.
     */
    public float LogoScale { get; set; } = 1.0f;

    /**
     * Memajukan waktu layar pembuka satu frame, atau langsung melewatinya jika pemain menekan tombol.
     * Mengembalikan true jika layar pembuka sudah selesai dan game siap masuk ke Main Menu.
     */
    public bool Update(float elapsedSeconds, InputRouter inputRouter)
    {
        // Tekan Enter/Space/A, Esc/Start, atau klik kiri mouse untuk langsung melewati layar pembuka.
        if ( inputRouter.IsMenuConfirmPressed() ||
            inputRouter.IsPauseTogglePressed() ||
            inputRouter.IsLeftClickJustPressed )
        {
            State.Skip();
        }
        // Jika tidak ada tombol yang ditekan, jalankan hitungan waktu seperti biasa.
        else
        {
            State.Update(elapsedSeconds);
        }

        return State.IsFinished;
    }

    /**
     * Menggambar logo di tengah layar dengan tingkat kejelasan mengikuti nilai Alpha dari SplashScreenState.
     * Jika logoFont belum dimuat (null), layar dibiarkan hitam saja agar game tidak crash.
     */
    public void Draw(GraphicsDevice graphicsDevice, SpriteBatch spriteBatch, SpriteFont? logoFont, Viewport viewport)
    {
        // Bersihkan seluruh layar menjadi hitam pekat setiap frame agar sisa gambar sebelumnya hilang.
        graphicsDevice.Clear(Color.Black);

        /**
         * Jika font belum siap atau logo masih/sudah sangat transparan (Alpha <= 0.001f),
         * lewati proses gambar agar kartu grafis tidak bekerja sia-sia.
         */
        if ( logoFont is null || State.Alpha <= 0.001f )
        {
            return;
        }

        // Mengukur lebar dan tinggi teks logo pada skala 1, lalu dikalikan LogoScale agar sesuai ukuran tampilnya.
        Vector2 logoSize = logoFont.MeasureString(LogoText) * LogoScale;
        // Rumus rata tengah: (ukuran layar - ukuran teks) * 0.5f membagi sisa ruang secara merata di kedua sisi.
        Vector2 logoPosition = new(
            ( viewport.Width - logoSize.X ) * 0.5f,
            ( viewport.Height - logoSize.Y ) * 0.5f
        );

        /**
         * Mulai batch gambar: digambar berurutan, mendukung transparansi (Color.White * State.Alpha),
         * dan memakai LinearClamp agar tepi huruf logo berukuran besar tampak halus.
         */
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, null, null);
        // Memanggil DrawString versi lengkap: tanpa rotasi (0f), titik acuan pojok kiri atas, dan skala LogoScale.
        spriteBatch.DrawString(
            logoFont,
            LogoText,
            logoPosition,
            Color.White * State.Alpha,
            0f,
            Vector2.Zero,
            LogoScale,
            SpriteEffects.None,
            0f
        );
        spriteBatch.End();
    }
}
