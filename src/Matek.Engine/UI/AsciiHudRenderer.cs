using System.Text;
using Matek.Core.Input;
using Matek.Core.Simulation;
using Matek.Core.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI;

/// <summary>
/// HUD gameplay bergaya terminal amber (konsisten dengan Main Menu &amp; Pause): panel VITALS di kiri atas
/// berisi bar HP ASCII, dan bar key-cap kontrol di dasar layar. Tanpa alokasi GC per-frame.
/// HUD digambar setelah dunia 3D, dalam batch 2D terpisah, sehingga selalu tampil di atas scene.
/// </summary>
public sealed class AsciiHudRenderer
{
    // Jarak panel dari tepi kiri & atas layar (px).
    private const int MarginPx = 18;
    // Ruang kosong di dalam panel antara tepi kotak dan teks (px), sisi kiri/kanan/atas/bawah.
    private const int PanelPaddingPx = 10;
    // Jarak bar petunjuk kontrol dari dasar layar (px), sama dengan menu agar posisinya konsisten.
    private const int HintBottomMarginPx = 18;
    // Jumlah sel karakter bar HP; 16 sel = tiap sel mewakili 6.25% HP.
    private const int HealthBarCells = 16;
    // Judul panel; const string disimpan sekali di assembly, bukan dibuat ulang tiap frame.
    private const string HeaderText = "VITALS";

    // StringBuilder dibuat sekali (kapasitas 64 char) lalu di-Clear() tiap pakai.
    // Membangun string dengan "+" atau $"..." di Draw() akan membuat objek baru 60x/detik
    // dan akhirnya memicu Garbage Collector (stutter). Clear() hanya me-reset panjang, buffer tetap.
    private readonly StringBuilder _hudBuffer = new(64);

    /// <summary>
    /// Gambar panel VITALS dan bar petunjuk kontrol untuk satu frame.
    /// </summary>
    /// <param name="spriteBatch">Batch 2D bersama; Begin/End dipanggil di dalam method ini.</param>
    /// <param name="pixelTexture">Tekstur putih 1x1 px; di-stretch ke Rectangle mana pun untuk kotak berwarna.</param>
    /// <param name="terminalFont">Font monospace utama; null = HUD tidak digambar.</param>
    /// <param name="smallFont">Font kecil untuk bar petunjuk; null = pakai <paramref name="terminalFont"/>.</param>
    /// <param name="simulationWorld">Sumber data gameplay (HP pemain). HUD hanya membaca, tidak mengubah.</param>
    /// <param name="viewport">Ukuran layar saat ini untuk posisi bar petunjuk.</param>
    /// <param name="activeDevice">Perangkat input terakhir, menentukan ikon tombol yang ditampilkan.</param>
    /// <param name="totalSeconds">Waktu total game (detik), penggerak animasi glitch.</param>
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
        // Guard: semua teks HUD butuh font. Tanpa font (content gagal dimuat) lewati saja, jangan crash.
        if ( terminalFont is null )
        {
            return;
        }

        // Glitch HUD dibuat lebih halus dari menu agar tidak mengganggu saat bermain
        // (intensitas ledakan glitch 0..1 dikali 0.5 = maksimal setengah kekuatan menu).
        float glitchIntensity = AsciiGlitch.BurstIntensity(totalSeconds) * 0.5f;
        // Seed acak berganti 24x per detik (mirip frame rate film) sehingga karakter glitch
        // berubah cepat tapi deterministik: seed sama = hasil acak sama.
        uint glitchSeed = ( uint )( totalSeconds * 24f );
        // LineSpacing = tinggi satu baris teks (px) termasuk jarak antar baris, dipakai sebagai satuan layout.
        float lineHeight = terminalFont.LineSpacing;

        // Satu batch untuk seluruh HUD: Deferred (urut sesuai panggilan), AlphaBlend (transparansi),
        // PointClamp (sampling nearest-neighbor: glyph bitmap tidak di-blur, tepi pixel tetap tajam).
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, null);

        // Baris HP: "HP  [████████░░░░░░░░] 100" — angka di-append langsung (StringBuilder.Append(int) bebas alokasi)
        // HealthRatio bernilai 0..1 (HP sekarang / HP maksimum).
        float healthRatio = simulationWorld.Player.HealthRatio;
        _hudBuffer.Clear();
        _hudBuffer.Append("HP  ");
        TerminalLayout.AppendProgressBar(_hudBuffer, healthRatio, HealthBarCells);
        _hudBuffer.Append(' ');
        // Rasio 0..1 diubah ke persen 0..100; MathF.Round lalu cast int agar tampil bilangan bulat.
        _hudBuffer.Append(( int )MathF.Round(healthRatio * 100f));

        // Panel gelap transparan di belakang teks agar terbaca di atas terrain apa pun
        // Lebar panel = lebar teks HP (baris terpanjang, termasuk tracking) + padding kiri & kanan.
        float panelWidth = TerminalTheme.MeasureTracked(terminalFont, _hudBuffer) + ( PanelPaddingPx * 2 );
        // Tinggi panel = 2.5 baris (header 1 baris + jeda 0.5 + baris HP 1) + padding atas & bawah.
        // Rectangle memakai int, jadi nilai float di-cast (dipotong ke bawah).
        var panelRectangle = new Rectangle(
            MarginPx,
            MarginPx,
            ( int )panelWidth,
            ( int )( ( lineHeight * 2.5f ) + ( PanelPaddingPx * 2 ) )
        );
        // Tekstur putih 1x1 diwarnai hitam dengan opacity 60%: terrain masih samar terlihat, teks tetap kontras.
        spriteBatch.Draw(pixelTexture, panelRectangle, Color.Black * 0.6f);
        // Garis aksen amber selebar 2px di tepi kiri panel, ciri khas gaya terminal.
        spriteBatch.Draw(pixelTexture, new Rectangle(panelRectangle.X, panelRectangle.Y, 2, panelRectangle.Height), TerminalTheme.Amber);

        // Titik awal teks = pojok panel + padding.
        var textOrigin = new Vector2(MarginPx + PanelPaddingPx, MarginPx + PanelPaddingPx);
        // Baris HP digambar 1.5 baris di bawah header (1 baris header + 0.5 jeda).
        TerminalTheme.DrawTrackedText(
            spriteBatch,
            terminalFont,
            _hudBuffer,
            textOrigin + new Vector2(0f, lineHeight * 1.5f),
            TerminalTheme.Amber
        );

        // Buffer dipakai ulang untuk header "VITALS". Aman karena DrawString di atas sudah membaca isi
        // buffer saat dipanggil (glyph disalin ke antrean batch), jadi Clear() tidak merusak baris HP.
        // 0.3f = peluang maksimal tiap huruf diganti glyph noise saat glitch penuh.
        _hudBuffer.Clear();
        AsciiGlitch.AppendGlitched(_hudBuffer, HeaderText, 0.3f * glitchIntensity, glitchSeed, AsciiGlitch.NoiseGlyphs);
        // Header pakai AmberDim (lebih redup) agar hierarki visual: label redup, nilai terang.
        TerminalTheme.DrawTrackedText(spriteBatch, terminalFont, _hudBuffer, textOrigin, TerminalTheme.AmberDim);

        // Operator ?? : pakai smallFont jika ada, kalau null pakai terminalFont (pasti non-null di sini).
        SpriteFont? hintFont = smallFont ?? terminalFont;
        // Bar petunjuk kontrol gameplay rata tengah di dasar layar; isi tombol menyesuaikan perangkat aktif.
        ControlHintBar.DrawCenteredAtBottom(
            spriteBatch,
            pixelTexture,
            hintFont,
            ControlHints.Gameplay(activeDevice),
            viewport,
            HintBottomMarginPx
        );

        // End mengirim semua sprite yang terkumpul ke GPU dalam sesedikit mungkin draw call.
        spriteBatch.End();
    }
}
