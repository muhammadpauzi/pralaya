using Matek.Core.UI;
using Matek.Engine.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI;

/// <summary>
/// Pre-screen logo minimalis: latar hitam murni dengan logo tipografi putih murni di tengah layar.
/// Kelas ini hanya bagian "tampilan" (render + baca input). Logika waktu fade-in/hold/fade-out
/// ada di <see cref="SplashScreenState"/> (Matek.Core) supaya bisa di-unit-test tanpa GPU.
/// </summary>
public sealed class SplashScreen
{
    /// <summary>
    /// State waktu splash: 0.6 detik fade-in, 2.0 detik tahan penuh, 0.6 detik fade-out.
    /// Property get-only + initializer: objek dibuat sekali, referensinya tidak bisa diganti dari luar.
    /// </summary>
    public SplashScreenState State { get; } = new(fadeInSeconds: 0.6f, holdSeconds: 2.0f, fadeOutSeconds: 0.6f);
    /// <summary>Teks logo yang digambar di tengah layar.</summary>
    public string LogoText { get; set; } = "MATEK";
    /// <summary>
    /// Faktor skala saat DrawString. 1.0 = ukuran asli font. Lebih tajam memakai font besar
    /// skala 1 daripada font kecil yang diperbesar (glyph bitmap jadi blur/kotak-kotak).
    /// </summary>
    public float LogoScale { get; set; } = 1.0f;

    /// <summary>
    /// Maju-kan timer splash satu frame, atau lewati splash jika pemain menekan tombol.
    /// </summary>
    /// <param name="elapsedSeconds">Durasi frame terakhir (detik), dari GameTime.ElapsedGameTime.</param>
    /// <param name="inputRouter">Sumber input gabungan Keyboard/Mouse/GamePad.</param>
    /// <returns>true jika splash sudah selesai dan game boleh pindah ke Main Menu.</returns>
    public bool Update(float elapsedSeconds, InputRouter inputRouter)
    {
        // Enter/Space/A, Esc/Start, atau klik kiri = pemain tidak sabar, langsung lewati splash.
        // Operator || berhenti di kondisi true pertama (short-circuit), jadi murah.
        if ( inputRouter.IsMenuConfirmPressed() ||
            inputRouter.IsPauseTogglePressed() ||
            inputRouter.IsLeftClickJustPressed )
        {
            State.Skip();
        }
        // Tidak ada input: jalankan timer normal sesuai waktu frame.
        else
        {
            State.Update(elapsedSeconds);
        }

        return State.IsFinished;
    }

    /// <summary>
    /// Gambar logo di tengah layar dengan opacity mengikuti <see cref="SplashScreenState.Alpha"/>.
    /// </summary>
    /// <param name="graphicsDevice">Dipakai untuk membersihkan back buffer jadi hitam.</param>
    /// <param name="spriteBatch">Batch 2D bersama milik game.</param>
    /// <param name="logoFont">Font logo; null jika content gagal dimuat (layar tetap hitam, tidak crash).</param>
    /// <param name="viewport">Ukuran area gambar saat ini (berubah jika window di-resize).</param>
    public void Draw(GraphicsDevice graphicsDevice, SpriteBatch spriteBatch, SpriteFont? logoFont, Viewport viewport)
    {
        // Clear = isi seluruh back buffer dengan satu warna; wajib tiap frame agar sisa frame lama hilang.
        graphicsDevice.Clear(Color.Black);

        // Guard: tanpa font tidak ada yang bisa digambar. Alpha hampir 0 (awal fade-in / akhir fade-out)
        // juga dilewati supaya tidak membuang draw call untuk teks yang tidak terlihat.
        if ( logoFont is null || State.Alpha <= 0.001f )
        {
            return;
        }

        // MeasureString mengembalikan lebar & tinggi teks (px) pada skala 1; dikali LogoScale
        // agar sama dengan ukuran yang benar-benar digambar.
        Vector2 logoSize = logoFont.MeasureString(LogoText) * LogoScale;
        // Rumus centering: (ukuranLayar - ukuranTeks) / 2 = sisa ruang dibagi rata kiri-kanan / atas-bawah.
        // Dikali 0.5f karena perkalian sedikit lebih murah dan jelas maksudnya "setengah".
        Vector2 logoPosition = new(
            ( viewport.Width - logoSize.X ) * 0.5f,
            ( viewport.Height - logoSize.Y ) * 0.5f
        );

        // Begin..End = satu batch: semua DrawString/Draw dikumpulkan lalu dikirim ke GPU sekaligus saat End.
        // Deferred: urutan gambar = urutan pemanggilan, tanpa sorting tambahan.
        // AlphaBlend: warna digabung dengan latar berdasar alpha, sehingga Color.White * Alpha memberi efek fade.
        // SamplerState.LinearClamp menjaga tepi huruf tetap halus saat dirender di ukuran 64pt
        // (filter bilinear cocok untuk logo besar / skala non-bulat; untuk teks terminal kecil dipakai PointClamp).
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, null, null);
        // Overload lengkap DrawString: rotation 0, origin (0,0) = pojok kiri atas, scale = LogoScale,
        // tanpa flip, layerDepth 0 (tidak dipakai di mode Deferred).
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
