using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pralaya.Engine.UI.Theme;

namespace Pralaya.Engine.UI.Components;

/**
 * Komponen "tutup tombol" (key-cap): kotak kecil abu-abu gelap polos (tanpa bingkai) berisi nama tombol, misalnya [W] atau [ENTER].
 * Dipakai oleh bar petunjuk tombol di bawah layar dan baris KEY BINDINGS di Settings.
 * Digambar dengan meregangkan tekstur putih 1x1 pixel, tanpa file gambar.
 *
 * Alasan pemisahan & `static class`: dipakai ulang di beberapa tempat (`ControlHintBar`, `UITabBar`, `UISettingRow`, `InventoryScreen`)
 * dan hanya melakukan pengukuran/penggambaran murni tanpa menyimpan state.
 *
 * Konteks: dipanggil di tahap `Draw()` di dalam blok `spriteBatch.Begin`/`End` oleh komponen lain yang menampilkan
 * tombol keyboard atau gamepad (mis. `ControlHintBar.Draw` memanggil `UIKeyCap.Draw` berulang untuk setiap tombol).
 *
 * Contoh: dengan `font` setinggi baris 18 px, `Height(font)` = 22 px. Untuk tombol `"W"` (lebar teks ~10 px),
 * `Width(font, "W")` mengembalikan 22 px (persegi); untuk `"ENTER"`, lebar menyesuaikan teks + 8 px padding.
 */
public static class UIKeyCap
{
    // Ruang kiri-kanan dan atas-bawah antara tepi kotak dan huruf (pixel).
    public const int PaddingX = 4;
    public const int PaddingY = 2;

    // Gaya "simple": isi abu-abu gelap padat dan huruf putih, tanpa bingkai.
    private static readonly Color Background = UITheme.SolidKeyCap;
    private static readonly Color Text = UITheme.TextActive;

    // Tinggi kotak (pixel) = tinggi baris font + ruang atas dan bawah.
    public static int Height(SpriteFont font) => font.LineSpacing + ( PaddingY * 2 );

    /**
     * Lebar kotak (pixel). Minimal berbentuk persegi agar tombol 1 huruf (W, A, S) tidak terlihat gepeng;
     * lebar teks dibulatkan ke atas agar huruf tidak terpotong.
     */
    public static int Width(SpriteFont font, string key) =>
        Math.Max(Height(font), ( int )MathF.Ceiling(font.MeasureString(key).X) + ( PaddingX * 2 ));

    /**
     * Menggambar satu kotak tombol dengan pojok kiri atas di position: kotak dulu, lalu huruf di tengahnya.
     * Mengembalikan lebar kotak (pixel) agar pemanggil tahu seberapa jauh harus menggeser posisi berikutnya.
     * Parameter `pixelTexture` dikirim dari luar agar berbagi satu tekstur 1x1 putih milik Engine;
     * `opacity` opsional (bawaan 1f) dipakai saat baris tidak disorot agar tampilan tetap tenang (mis. di Settings).
     */
    public static int Draw(SpriteBatch spriteBatch, Texture2D pixelTexture, SpriteFont font, string key, Vector2 position, float opacity = 1f)
    {
        var keyHeight = Height(font);
        var keyWidth = Width(font, key);
        // Koordinat dibulatkan ke bilangan bulat karena Rectangle hanya menerima int, dan agar huruf tetap tajam.
        var keyX = ( int )MathF.Round(position.X);
        var keyY = ( int )MathF.Round(position.Y);
        spriteBatch.Draw(pixelTexture, new Rectangle(keyX, keyY, keyWidth, keyHeight), Background * opacity);

        // Huruf rata tengah horizontal: kiri kotak + (lebar kotak - lebar teks) / 2. Vertikal cukup ditambah PaddingY.
        var textPosition = new Vector2(
            MathF.Round(keyX + ( ( keyWidth - font.MeasureString(key).X ) * 0.5f )),
            keyY + PaddingY
        );
        spriteBatch.DrawString(font, key, textPosition, Text * opacity);
        return keyWidth;
    }
}
