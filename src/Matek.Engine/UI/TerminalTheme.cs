using System.Text;
using Matek.Core.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI;

/**
 * Gaya tampilan terminal warna amber (oranye kekuningan) yang dipakai bersama oleh semua layar
 * (Main Menu, Pause, dan HUD): berisi palet warna, fungsi teks berjarak, latar karakter acak,
 * serta efek garis layar CRT. Satu sumber gaya membuat seluruh layar terlihat seragam.
 * Dibuat static karena hanya berisi daftar warna dan fungsi bantu tanpa data per objek.
 */
public static class TerminalTheme
{
    /**
     * Palet warna (merah, hijau, biru 0..255). Memakai static readonly (bukan const) karena Color adalah struct,
     * sedangkan C# hanya mengizinkan const untuk tipe dasar seperti int, float, atau string.
     */
    // Amber: warna utama untuk teks aktif dan sorotan, meniru monitor tabung jadul tahun 80-an.
    public static readonly Color Amber = new(255, 176, 64);
    // AmberMuted: warna amber agak redup untuk teks pendukung seperti subjudul dan menu yang belum dipilih.
    public static readonly Color AmberMuted = new(205, 145, 70);
    // AmberDim: warna amber gelap untuk label kecil, bayangan judul, dan hiasan latar.
    public static readonly Color AmberDim = new(140, 92, 38);
    // HintText: abu-abu netral untuk nama aksi di bar petunjuk tombol agar tidak mencuri perhatian dari menu.
    public static readonly Color HintText = new(170, 170, 170);
    // InverseText: warna hampir hitam kecokelatan untuk teks di atas kotak sorotan amber.
    public static readonly Color InverseText = new(18, 12, 6);
    /**
     * SplitRed/SplitCyan: warna bayangan merah dan biru untuk efek pergeseran warna saat layar mengalami glitch.
     * Mengalikan Color * 0.6f akan meredupkan seluruh komponen warna sekaligus tingkat transparansinya (60%),
     * cara yang benar membuat warna transparan di MonoGame saat memakai BlendState.AlphaBlend.
     */
    public static readonly Color SplitRed = new Color(255, 40, 70) * 0.6f;
    public static readonly Color SplitCyan = new Color(40, 220, 255) * 0.6f;

    // Jarak tambahan antar huruf (pixel) untuk judul dan label agar terlihat lebih lega.
    public const float TrackingPx = 2f;

    /**
     * Contoh 16 huruf "0" untuk mengukur lebar satu kolom karakter. Mengukur banyak huruf sekaligus lalu dibagi
     * memberi nilai rata-rata yang lebih tepat dibanding mengukur 1 huruf saja.
     */
    private const string CellMeasureSample = "0000000000000000";

    /**
     * Menghitung lebar rata-rata satu huruf di font monospace.
     * Jangan mengukur pakai huruf blok "█" karena kotaknya lebih lebar daripada jarak geser hurufnya,
     * yang bisa membuat latar noise berhenti sebelum menyentuh tepi kanan layar.
     */
    public static float CellWidth(SpriteFont font) => font.MeasureString(CellMeasureSample).X / CellMeasureSample.Length;

    /**
     * Menghitung lebar total teks (pixel) termasuk jarak tambahan antar huruf.
     * Jarak tambahan hanya ada di sela-sela huruf, jadi jumlahnya (panjang teks - 1); Math.Max mencegah angka minus jika teks kosong.
     */
    public static float MeasureTracked(SpriteFont font, StringBuilder text) =>
        font.MeasureString(text).X + (Math.Max(0, text.Length - 1) * TrackingPx);

    // Menggambar teks dengan jarak antar huruf tambahan (TrackingPx) pada posisi yang dibulatkan ke pixel utuh.
    public static void DrawTrackedText(SpriteBatch spriteBatch, SpriteFont font, StringBuilder text, Vector2 position, Color color)
    {
        /**
         * Jarak huruf ditambah sementara lewat SpriteFont.Spacing, lalu dikembalikan seperti semula
         * karena font ini dipakai bersama oleh layar lain.
         */
        float originalSpacing = font.Spacing;
        font.Spacing = originalSpacing + TrackingPx;
        /**
         * Dibulatkan ke bilangan bulat: posisi pecahan (misalnya x = 100.5) membuat huruf jatuh di antara pixel
         * sehingga terlihat agak buram. Angka bulat membuat teks terminal tampil tajam.
         */
        spriteBatch.DrawString(font, text, new Vector2(MathF.Round(position.X), MathF.Round(position.Y)), color);
        font.Spacing = originalSpacing;
    }

    // Menggambar teks berjarak yang posisinya rata tengah secara horizontal terhadap garis tengah centerX.
    public static void DrawCenteredTrackedText(
        SpriteBatch spriteBatch,
        SpriteFont font,
        StringBuilder text,
        float centerX,
        float top,
        Color color)
    {
        /**
         * Rumus rata tengah: posisi kiri = titik tengah - setengah lebar teks.
         * Lebar diukur termasuk jarak antar huruf agar benar-benar simetris.
         */
        float textWidth = MeasureTracked(font, text);
        DrawTrackedText(spriteBatch, font, text, new Vector2(centerX - (textWidth * 0.5f), top), color);
    }

    /**
     * Menggambar latar belakang berupa kisi-kisi karakter acak yang tipis di seluruh layar;
     * saat terjadi efek glitch, karakter acak ini muncul lebih padat dan terang.
     * Menggunakan lineBuffer dari pemanggil agar tidak membuat objek teks baru di setiap frame.
     */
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
        /**
         * Jumlah kolom dan baris = ukuran layar dibagi ukuran satu huruf.
         * Ditambah 1 agar sisa ruang di tepi kanan dan bawah layar tetap tertutup penuh.
         */
        int columns = (int)(viewport.Width / cellWidth) + 1;
        int rows = (int)(viewport.Height / cellHeight) + 1;
        // Kepadatan adalah peluang tiap kotak terisi karakter: 22% saat normal, naik hingga 47% saat glitch penuh.
        float density = 0.22f + (0.25f * glitchIntensity);
        // Tingkat kejelasan (opacity) ikut naik hingga 2 kali lipat saat glitch.
        Color noiseColor = Color.White * (baseOpacity * (1f + glitchIntensity));

        /**
         * Menggambar satu baris sekaligus (bukan satu huruf per panggilan) jauh lebih ringan bagi GPU;
         * lineBuffer dibersihkan tiap baris sehingga tidak memesan memori baru saat layar digambar.
         */
        for (int row = 0; row < rows; row++)
        {
            lineBuffer.Clear();
            AsciiGlitch.AppendNoiseRow(lineBuffer, columns, row, totalSeconds, density);
            // Posisi Y dibulatkan ke angka bulat supaya tiap baris karakter acak tampak tajam.
            spriteBatch.DrawString(font, lineBuffer, new Vector2(0f, MathF.Round(row * cellHeight)), noiseColor);
        }
    }

    // Menggambar kedipan amber tipis saat glitch dan garis-garis horizontal ala monitor CRT di atas seluruh layar.
    public static void DrawCrtOverlay(SpriteBatch spriteBatch, Texture2D pixelTexture, Viewport viewport, float glitchIntensity)
    {
        // Kedipan layar: kotak amber seluas layar dengan transparansi maksimal 5% (hilang saat glitchIntensity = 0).
        spriteBatch.Draw(pixelTexture, new Rectangle(0, 0, viewport.Width, viewport.Height), Amber * (0.05f * glitchIntensity));
        /**
         * Garis scanline: menggambar garis hitam setinggi 1 pixel setiap jarak 3 pixel untuk meniru garis-garis
         * pada layar monitor tabung (CRT). Transparansi 22% cukup terasa tanpa mengganggu pembacaan teks.
         */
        for (int scanlineY = 0; scanlineY < viewport.Height; scanlineY += 3)
        {
            spriteBatch.Draw(pixelTexture, new Rectangle(0, scanlineY, viewport.Width, 1), Color.Black * 0.22f);
        }
    }
}
