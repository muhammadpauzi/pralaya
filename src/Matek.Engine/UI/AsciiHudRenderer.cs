using System.Text;
using Matek.Core.Input;
using Matek.Core.Simulation;
using Matek.Core.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI;

/**
 * Tampilan info pemain (HUD) saat bermain dengan gaya terminal amber yang sama dengan Main Menu dan Pause:
 * berisi panel VITALS di pojok kiri atas untuk bar nyawa (HP) serta bar petunjuk tombol di bawah layar.
 * Dirancang agar tidak memesan memori baru tiap frame sehingga game tetap mulus.
 * HUD digambar setelah dunia 3D selesai dirender agar selalu muncul di lapisan paling depan.
 */
public sealed class AsciiHudRenderer
{
    // Jarak panel dari tepi kiri dan atas layar (pixel).
    private const int MarginPx = 18;
    // Ruang kosong di dalam panel antara tepi kotak dan teks (pixel) untuk semua sisi.
    private const int PanelPaddingPx = 10;
    // Jarak bar petunjuk tombol dari tepi bawah layar (pixel), disamakan dengan menu agar posisinya seragam.
    private const int HintBottomMarginPx = 18;
    // Jumlah kotak karakter pada bar HP; 16 kotak berarti tiap 1 kotak mewakili 6.25% nyawa.
    private const int HealthBarCells = 16;
    // Judul panel; disimpan sebagai const agar tidak dibuat ulang di memori setiap frame.
    private const string HeaderText = "VITALS";

    /**
     * Penampung teks yang dibuat sekali (kapasitas 64 huruf) lalu dikosongkan ulang (Clear) tiap dipakai.
     * Menyambung teks dengan "+" di dalam Draw() akan membuat objek baru 60 kali per detik
     * dan membuat game patah-patah saat pembersihan memori otomatis. Clear() hanya mereset panjangnya.
     */
    private readonly StringBuilder _hudBuffer = new(64);

    /**
     * Menggambar panel VITALS dan bar petunjuk tombol untuk satu frame.
     * Nilai terminalFont yang null berarti font gagal dimuat, jadi HUD dilewati saja agar tidak crash.
     */
    public void Draw(
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont? terminalFont,
        SpriteFont? smallFont,
        SimulationWorld simulationWorld,
        Viewport viewport,
        InputDeviceKind activeDevice,
        float totalSeconds)
    {
        // Semua teks HUD butuh font. Jika font belum siap (null), hentikan proses gambar agar game tidak error.
        if ( terminalFont is null )
        {
            return;
        }

        /**
         * Efek gangguan layar (glitch) di HUD dibuat setengah kekuatan menu
         * supaya tidak mengganggu pandangan pemain saat bermain.
         */
        float glitchIntensity = AsciiGlitch.BurstIntensity(totalSeconds) * 0.5f;
        /**
         * Nilai acak diganti 24 kali per detik (mirip kecepatan gambar film) agar huruf acak berubah cepat
         * namun tetap konsisten untuk waktu yang sama.
         */
        uint glitchSeed = ( uint )( totalSeconds * 24f );
        // Tinggi satu baris teks (pixel) termasuk jarak antar baris, dipakai sebagai patokan ukuran tata letak.
        float lineHeight = terminalFont.LineSpacing;

        /**
         * Satu kelompok gambar untuk seluruh HUD: digambar berurutan sesuai panggilan, mendukung transparansi,
         * dan memakai PointClamp agar tepi huruf bitmap tetap tajam tanpa dihaluskan.
         */
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, null);

        /**
         * Menyusun baris nyawa: "HP  [████████░░░░░░░░] 100".
         * HealthRatio bernilai 0..1 (perbandingan nyawa sekarang dengan nyawa maksimal).
         */
        float healthRatio = simulationWorld.Player.HealthRatio;
        _hudBuffer.Clear();
        _hudBuffer.Append("HP  ");
        TerminalLayout.AppendProgressBar(_hudBuffer, healthRatio, HealthBarCells);
        _hudBuffer.Append(' ');
        // Ubah rasio 0..1 menjadi persen 0..100 lalu bulatkan ke bilangan bulat.
        _hudBuffer.Append(( int )MathF.Round(healthRatio * 100f));

        /**
         * Menggambar kotak panel gelap transparan di belakang teks agar tulisan tetap mudah dibaca di atas tanah apa pun.
         * Lebar panel = lebar teks HP (baris paling panjang) + ruang tepi kiri dan kanan.
         */
        float panelWidth = TerminalTheme.MeasureTracked(terminalFont, _hudBuffer) + ( PanelPaddingPx * 2 );
        /**
         * Tinggi panel = 2.5 baris (1 baris judul + 0.5 baris jeda + 1 baris HP) + ruang tepi atas dan bawah.
         * Rectangle memakai bilangan bulat, jadi nilai pecahan diubah ke int.
         */
        var panelRectangle = new Rectangle(
            MarginPx,
            MarginPx,
            ( int )panelWidth,
            ( int )( ( lineHeight * 2.5f ) + ( PanelPaddingPx * 2 ) )
        );
        // Tekstur putih 1x1 diwarnai hitam dengan kepekatan 60%: latar dunia masih terlihat samar, teks tetap jelas.
        spriteBatch.Draw(pixelTexture, panelRectangle, Color.Black * 0.6f);
        // Garis hiasan amber selebar 2 pixel di sisi kiri panel, sebagai ciri khas terminal.
        spriteBatch.Draw(pixelTexture, new Rectangle(panelRectangle.X, panelRectangle.Y, 2, panelRectangle.Height), TerminalTheme.Amber);

        // Titik awal teks = posisi pojok panel ditambah ruang tepi.
        var textOrigin = new Vector2(MarginPx + PanelPaddingPx, MarginPx + PanelPaddingPx);
        // Baris HP digambar 1.5 baris di bawah judul (1 baris judul + 0.5 baris jarak).
        TerminalTheme.DrawTrackedText(
            spriteBatch,
            terminalFont,
            _hudBuffer,
            textOrigin + new Vector2(0f, lineHeight * 1.5f),
            TerminalTheme.Amber
        );

        /**
         * Penampung teks dipakai ulang untuk judul "VITALS". Ini aman karena DrawTrackedText di atas
         * sudah menyalin huruf-hurufnya saat dipanggil, jadi Clear() tidak merusak baris HP.
         * Peluang tiap huruf teracak maksimal 30% saat glitch penuh.
         */
        _hudBuffer.Clear();
        AsciiGlitch.AppendGlitched(_hudBuffer, HeaderText, 0.3f * glitchIntensity, glitchSeed, AsciiGlitch.NoiseGlyphs);
        // Judul memakai warna amber gelap (AmberDim) agar label lebih redup dibanding angka nyawa.
        TerminalTheme.DrawTrackedText(spriteBatch, terminalFont, _hudBuffer, textOrigin, TerminalTheme.AmberDim);

        // Pakai smallFont jika tersedia; jika belum ada (null), gunakan terminalFont.
        SpriteFont? hintFont = smallFont ?? terminalFont;
        /**
         * Pita gelap transparan selebar layar di belakang bar petunjuk tombol: tanpa ini, teks abu-abu
         * akan tenggelam di atas warna tanah yang terang. Tingginya = tinggi tombol + jarak bawah di kedua sisi.
         */
        int hintStripHeight = ControlHintBar.Height(hintFont) + ( HintBottomMarginPx * 2 );
        spriteBatch.Draw(
            pixelTexture,
            new Rectangle(0, viewport.Height - hintStripHeight, viewport.Width, hintStripHeight),
            Color.Black * 0.6f
        );

        // Menggambar bar petunjuk tombol tepat di tengah bawah layar sesuai perangkat input yang aktif dipakai.
        ControlHintBar.DrawCenteredAtBottom(
            spriteBatch,
            pixelTexture,
            hintFont,
            ControlHints.Gameplay(activeDevice),
            viewport,
            HintBottomMarginPx
        );

        // Mengakhiri batch dan mengirim semua gambar HUD sekaligus ke kartu grafis.
        spriteBatch.End();
    }
}
