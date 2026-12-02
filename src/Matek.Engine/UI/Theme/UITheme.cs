using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI.Theme;

/**
 * Gaya tampilan bersama untuk semua layar (Main Menu, Pause, HUD): palet emas di atas latar gelap
 * dan fungsi bantu teks rata tengah. Satu sumber gaya membuat seluruh layar terlihat seragam.
 * Dibuat static karena hanya berisi daftar warna dan fungsi bantu tanpa data per objek.
 */
public static class UITheme
{
    /**
     * Palet warna (merah, hijau, biru 0..255). Memakai static readonly (bukan const) karena Color adalah struct,
     * sedangkan C# hanya mengizinkan const untuk tipe dasar seperti int, float, atau string.
     */
    // GoldLight: emas terang, warna bagian atas tombol dan teks penting (judul, angka).
    public static readonly Color GoldLight = new(236, 208, 150);
    // GoldDark: emas gelap kecokelatan, warna bagian bawah tombol (ujung gradasi).
    public static readonly Color GoldDark = new(176, 132, 68);
    // GoldMuted: emas redup untuk teks pendukung seperti subjudul dan tombol yang belum dipilih.
    public static readonly Color GoldMuted = new(190, 165, 120);
    // PanelFill: cokelat hampir hitam untuk isi panel dan tombol yang tidak dipilih.
    public static readonly Color PanelFill = new(24, 20, 14);
    // TextOnGold: hampir hitam untuk teks di atas permukaan emas agar kontrasnya tinggi.
    public static readonly Color TextOnGold = new(26, 20, 12);
    // HintText: abu-abu netral untuk nama aksi di bar petunjuk tombol agar tidak mencuri perhatian.
    public static readonly Color HintText = new(170, 170, 170);

    /**
     * Menggambar teks rata tengah horizontal terhadap garis centerX, dengan sisi atas di posisi top.
     * Posisi dibulatkan ke pixel utuh: posisi pecahan membuat huruf jatuh di antara pixel sehingga terlihat buram.
     */
    public static void DrawCenteredText(SpriteBatch spriteBatch, SpriteFont font, string text, float centerX, float top, Color color)
    {
        // Rumus rata tengah: posisi kiri = titik tengah - setengah lebar teks.
        var textWidth = font.MeasureString(text).X;
        spriteBatch.DrawString(font, text, new Vector2(MathF.Round(centerX - ( textWidth * 0.5f )), MathF.Round(top)), color);
    }
}
