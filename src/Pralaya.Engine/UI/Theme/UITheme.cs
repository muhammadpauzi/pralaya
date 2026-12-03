using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Pralaya.Engine.UI.Theme;

/**
 * Gaya tampilan bersama untuk semua layar (Main Menu, Pause, Settings, HUD): teks putih di atas latar gelap
 * (emas hanya untuk debu latar dan kubus pemain) dan fungsi bantu teks rata tengah. Satu sumber gaya membuat seluruh layar terlihat seragam.
 * Dipisah dari UISize (ukuran) dan UITextures (pembuat tekstur) agar tiap file di Theme/ punya satu tanggung jawab jelas.
 * Dibuat static karena hanya berisi daftar warna dan fungsi bantu tanpa data per objek.
 *
 * Konteks: direferensikan oleh hampir seluruh komponen UI (`UIButton`, `UITabBar`, `UISettingRow`, `UISlider`,
 * `UIToggle`, `UIKeyCap`, `ControlHintBar`, `UIParticleField`) dan layar (`MainMenuScreen`, `HudRenderer`, dll.)
 * pada tahap `Draw()`.
 *
 * Contoh: untuk teks tombol yang di-hover dengan `hoverAmount = 0.5f`, komponen memanggil
 * `Color.Lerp(UITheme.TextMuted, UITheme.TextActive, 0.5f)` untuk memadukan putih 40% menuju putih 100%,
 * lalu menaruhnya rata tengah dengan `UITheme.DrawCenteredText(spriteBatch, font, "RESUME", 640, 300, color)`.
 */
public static class UITheme
{
    /**
     * Palet warna (merah, hijau, biru 0..255). Memakai static readonly (bukan const) karena Color adalah struct,
     * sedangkan C# hanya mengizinkan const untuk tipe dasar seperti int, float, atau string.
     */
    // GoldLight: emas terang untuk debu latar (UIParticleField) dan kubus pemain.
    public static readonly Color GoldLight = new(236, 208, 150);
    // HintText: putih redup untuk nama aksi di bar petunjuk tombol agar tidak mencuri perhatian.
    public static readonly Color HintText = Color.White * 0.55f;

    /**
     * Warna teks gaya "simple": putih penuh untuk yang aktif/di-hover, putih transparan untuk yang tidak aktif.
     * Color.White * 0.4f mengalikan semua komponen termasuk alpha (premultiplied alpha), cara MonoGame membuat warna transparan.
     */
    public static readonly Color TextActive = Color.White;
    public static readonly Color TextMuted = Color.White * 0.4f;
    // LineSubtle: jalur tipis (scrollbar, bar HP) yang hampir tak terlihat.
    public static readonly Color LineSubtle = Color.White * 0.12f;

    /**
     * Abu-abu PADAT (tidak transparan) untuk bagian yang saling tumpuk, seperti pegangan slider di atas jalurnya:
     * warna transparan akan memperlihatkan jalur di belakang pegangan, warna padat menutupnya rapat.
     * SolidMuted kira-kira setara TextMuted di atas latar hitam; SolidTrack untuk jalur; SolidKeyCap untuk isi key-cap.
     */
    public static readonly Color SolidMuted = new(110, 110, 110);
    public static readonly Color SolidTrack = new(48, 48, 48);
    public static readonly Color SolidKeyCap = new(40, 40, 40);

    /**
     * Menggambar teks rata tengah horizontal terhadap garis centerX, dengan sisi atas di posisi top.
     * Parameter spriteBatch, font, text, dan color dikirim dari layar pemanggil agar UITheme tetap statis tanpa
     * memegang aset font sendiri. Posisi dibulatkan ke pixel utuh: posisi pecahan membuat huruf jatuh di antara pixel
     * sehingga terlihat buram.
     */
    public static void DrawCenteredText(SpriteBatch spriteBatch, SpriteFont font, string text, float centerX, float top, Color color)
    {
        // Rumus rata tengah: posisi kiri = titik tengah - setengah lebar teks.
        var textWidth = font.MeasureString(text).X;
        spriteBatch.DrawString(font, text, new Vector2(MathF.Round(centerX - ( textWidth * 0.5f )), MathF.Round(top)), color);
    }
}
