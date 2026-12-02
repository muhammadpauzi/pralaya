using System.Text;
using Matek.Core.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI;

/// <summary>
/// Gaya visual terminal amber bersama untuk semua layar (Main Menu, Pause, HUD): palet warna,
/// teks ber-tracking, grid noise ASCII, dan scanline CRT. Satu sumber gaya = tampilan konsisten.
/// Kelas static: tidak punya state per-instance, cukup kumpulan konstanta warna dan helper gambar.
/// </summary>
public static class TerminalTheme
{
    // Palet warna (RGB 0..255). static readonly, bukan const, karena Color adalah struct
    // dan C# hanya mengizinkan const untuk tipe primitif/string.
    // Amber: warna utama teks aktif & highlight, meniru monitor fosfor amber tahun 80-an.
    public static readonly Color Amber = new(255, 176, 64);
    // AmberMuted: amber sedikit redup untuk teks sekunder (subjudul, item menu tidak terpilih).
    public static readonly Color AmberMuted = new(205, 145, 70);
    // AmberDim: amber gelap untuk label, bayangan judul, dan elemen latar.
    public static readonly Color AmberDim = new(140, 92, 38);
    // HintText: abu-abu netral untuk nama aksi di bar petunjuk kontrol, agar tidak bersaing dengan menu.
    public static readonly Color HintText = new(170, 170, 170);
    // InverseText: hampir hitam kecokelatan, warna teks di atas blok highlight amber (inverse video).
    public static readonly Color InverseText = new(18, 12, 6);
    // SplitRed/SplitCyan: salinan teks untuk efek RGB split saat glitch.
    // Color * 0.6f mengalikan semua channel (termasuk alpha) = premultiplied alpha 60%,
    // cara benar membuat warna transparan di MonoGame dengan BlendState.AlphaBlend.
    public static readonly Color SplitRed = new Color(255, 40, 70) * 0.6f;
    public static readonly Color SplitCyan = new Color(40, 220, 255) * 0.6f;

    /// <summary>Jarak antar huruf tambahan (px) untuk label &amp; judul.</summary>
    public const float TrackingPx = 2f;

    // Sampel 16 karakter "0" untuk mengukur lebar sel. Mengukur banyak karakter lalu dibagi
    // memberi rata-rata advance yang lebih akurat daripada mengukur 1 karakter (pembulatan per glyph).
    private const string CellMeasureSample = "0000000000000000";

    /// <summary>
    /// Lebar satu sel karakter = advance rata-rata glyph ASCII. Jangan ukur dari "█": bounding box
    /// blok lebih lebar dari advance sebenarnya sehingga grid berhenti sebelum tepi kanan layar.
    /// </summary>
    /// <param name="font">Font monospace yang dipakai grid.</param>
    /// <returns>Lebar satu kolom karakter dalam px (bisa pecahan, mis. 8.4).</returns>
    public static float CellWidth(SpriteFont font) => font.MeasureString(CellMeasureSample).X / CellMeasureSample.Length;

    /// <summary>
    /// Lebar teks (px) termasuk tracking tambahan. Tracking hanya ada di antara huruf, jadi
    /// jumlahnya (panjang - 1) celah; Math.Max mencegah nilai negatif untuk teks kosong.
    /// </summary>
    /// <param name="font">Font untuk mengukur.</param>
    /// <param name="text">Teks di StringBuilder (MeasureString menerima StringBuilder tanpa alokasi string).</param>
    /// <returns>Lebar total teks ber-tracking dalam px.</returns>
    public static float MeasureTracked(SpriteFont font, StringBuilder text) =>
        font.MeasureString(text).X + (Math.Max(0, text.Length - 1) * TrackingPx);

    /// <summary>
    /// Gambar teks dengan tracking <see cref="TrackingPx"/> di posisi yang dibulatkan ke pixel utuh.
    /// </summary>
    /// <param name="spriteBatch">Batch yang sudah di-Begin oleh pemanggil.</param>
    /// <param name="font">Font yang dipakai (Spacing-nya diubah sementara lalu dikembalikan).</param>
    /// <param name="text">Teks yang digambar.</param>
    /// <param name="position">Pojok kiri atas teks (px).</param>
    /// <param name="color">Warna teks.</param>
    public static void DrawTrackedText(SpriteBatch spriteBatch, SpriteFont font, StringBuilder text, Vector2 position, Color color)
    {
        // Tracking ditambah sementara lewat SpriteFont.Spacing; font dipakai bersama layar lain sehingga
        // nilai aslinya dikembalikan. DrawString menghitung posisi glyph saat dipanggil, jadi aman.
        // Spacing = jarak ekstra (px) yang ditambahkan SpriteFont di antara setiap pasangan karakter.
        float originalSpacing = font.Spacing;
        font.Spacing = originalSpacing + TrackingPx;
        // MathF.Round ke pixel utuh: posisi pecahan (mis. x = 100.5) membuat glyph jatuh di antara pixel
        // sehingga tampak buram/goyang. Koordinat bulat + PointClamp = teks terminal tajam.
        spriteBatch.DrawString(font, text, new Vector2(MathF.Round(position.X), MathF.Round(position.Y)), color);
        font.Spacing = originalSpacing;
    }

    /// <summary>
    /// Gambar teks ber-tracking yang rata tengah horizontal terhadap <paramref name="centerX"/>.
    /// </summary>
    /// <param name="spriteBatch">Batch yang sudah di-Begin.</param>
    /// <param name="font">Font teks.</param>
    /// <param name="text">Teks yang digambar.</param>
    /// <param name="centerX">Koordinat X garis tengah (biasanya viewport.Width / 2).</param>
    /// <param name="top">Koordinat Y sisi atas teks.</param>
    /// <param name="color">Warna teks.</param>
    public static void DrawCenteredTrackedText(
        SpriteBatch spriteBatch,
        SpriteFont font,
        StringBuilder text,
        float centerX,
        float top,
        Color color)
    {
        // Rumus centering: kiri = tengah - lebar / 2. Lebar diukur termasuk tracking supaya
        // teks benar-benar simetris; pembulatan pixel dilakukan di DrawTrackedText.
        float textWidth = MeasureTracked(font, text);
        DrawTrackedText(spriteBatch, font, text, new Vector2(centerX - (textWidth * 0.5f), top), color);
    }

    /// <summary>
    /// Latar grid karakter acak abu-abu transparan selebar layar; saat glitch makin padat &amp; terang.
    /// <paramref name="lineBuffer"/> milik pemanggil agar tidak ada alokasi per frame.
    /// </summary>
    /// <param name="spriteBatch">Batch yang sudah di-Begin.</param>
    /// <param name="font">Font monospace untuk karakter noise.</param>
    /// <param name="lineBuffer">Buffer milik pemanggil, diisi ulang per baris.</param>
    /// <param name="viewport">Ukuran layar untuk menghitung jumlah kolom &amp; baris.</param>
    /// <param name="totalSeconds">Waktu total, agar pola noise berubah pelan seiring waktu.</param>
    /// <param name="glitchIntensity">0..1; makin besar makin padat dan terang.</param>
    /// <param name="baseOpacity">Opacity dasar noise (default 6%); Pause memakai 4% agar lebih tipis.</param>
    public static void DrawNoiseField(
        SpriteBatch spriteBatch,
        SpriteFont font,
        StringBuilder lineBuffer,
        Viewport viewport,
        float totalSeconds,
        float glitchIntensity,
        float baseOpacity = 0.06f)
    {
        float cellWidth = CellWidth(font);
        float cellHeight = font.LineSpacing;
        // Jumlah kolom/baris = ukuran layar / ukuran sel. Cast int memotong ke bawah,
        // jadi +1 memastikan sel sisa di tepi kanan/bawah tetap tertutup noise.
        int columns = (int)(viewport.Width / cellWidth) + 1;
        int rows = (int)(viewport.Height / cellHeight) + 1;
        // Kepadatan = peluang tiap sel berisi karakter: 22% normal, naik sampai 47% saat glitch penuh.
        float density = 0.22f + (0.25f * glitchIntensity);
        // Opacity noise ikut naik sampai 2x lipat saat glitch (1 + intensitas).
        Color noiseColor = Color.White * (baseOpacity * (1f + glitchIntensity));

        // Satu DrawString per baris (bukan per karakter) = jauh lebih sedikit panggilan; buffer di-Clear
        // tiap baris sehingga tidak ada string baru yang dialokasikan.
        for (int row = 0; row < rows; row++)
        {
            lineBuffer.Clear();
            AsciiGlitch.AppendNoiseRow(lineBuffer, columns, row, totalSeconds, density);
            // Y dibulatkan ke pixel utuh supaya tiap baris noise tajam.
            spriteBatch.DrawString(font, lineBuffer, new Vector2(0f, MathF.Round(row * cellHeight)), noiseColor);
        }
    }

    /// <summary>Kedipan amber singkat saat glitch, lalu scanline CRT tiap 3px di atas semuanya.</summary>
    /// <param name="spriteBatch">Batch yang sudah di-Begin; panggil paling akhir agar overlay di atas semua elemen.</param>
    /// <param name="pixelTexture">Tekstur putih 1x1 px yang di-stretch menjadi kotak/garis.</param>
    /// <param name="viewport">Ukuran layar yang ditutup overlay.</param>
    /// <param name="glitchIntensity">0..1; mengatur kekuatan kedipan amber.</param>
    public static void DrawCrtOverlay(SpriteBatch spriteBatch, Texture2D pixelTexture, Viewport viewport, float glitchIntensity)
    {
        // Kedipan: kotak amber selayar dengan opacity maksimal 5%. Saat intensitas 0, alpha 0 = tidak terlihat.
        spriteBatch.Draw(pixelTexture, new Rectangle(0, 0, viewport.Width, viewport.Height), Amber * (0.05f * glitchIntensity));
        // Scanline: garis hitam setinggi 1px setiap 3px (1 gelap, 2 normal) meniru celah antar baris
        // berkas elektron monitor CRT. Opacity 22% cukup terasa tanpa membuat teks sulit dibaca.
        for (int scanlineY = 0; scanlineY < viewport.Height; scanlineY += 3)
        {
            spriteBatch.Draw(pixelTexture, new Rectangle(0, scanlineY, viewport.Width, 1), Color.Black * 0.22f);
        }
    }
}
