using Matek.Engine.UI.Theme;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI.Components;

/**
 * Komponen "tutup tombol" (key-cap): kotak kecil bergaris tipis berisi nama tombol, misalnya [W] atau [ENTER].
 * Dipakai oleh bar petunjuk tombol di bawah layar dan baris KEY BINDINGS di Settings.
 * Digambar dengan meregangkan tekstur putih 1x1 pixel, tanpa file gambar.
 */
public static class UIKeyCap
{
    // Ruang kiri-kanan dan atas-bawah antara tepi kotak dan huruf (pixel).
    public const int PaddingX = 4;
    public const int PaddingY = 2;

    // Gaya "simple": isi putih sangat tipis, bingkai putih transparan 1 pixel, dan huruf putih.
    private static readonly Color Background = Color.White * 0.06f;
    private static readonly Color Border = Color.White * 0.3f;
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
     */
    public static int Draw(SpriteBatch spriteBatch, Texture2D pixelTexture, SpriteFont font, string key, Vector2 position, float opacity = 1f)
    {
        var keyHeight = Height(font);
        var keyWidth = Width(font, key);
        // Koordinat dibulatkan ke bilangan bulat karena Rectangle hanya menerima int, dan agar huruf tetap tajam.
        var keyX = ( int )MathF.Round(position.X);
        var keyY = ( int )MathF.Round(position.Y);
        spriteBatch.Draw(pixelTexture, new Rectangle(keyX, keyY, keyWidth, keyHeight), Background * opacity);
        // Bingkai 1 pixel: empat garis (atas, bawah, kiri, kanan) dari tekstur 1x1 yang diregangkan.
        var borderColor = Border * opacity;
        spriteBatch.Draw(pixelTexture, new Rectangle(keyX, keyY, keyWidth, 1), borderColor);
        spriteBatch.Draw(pixelTexture, new Rectangle(keyX, keyY + keyHeight - 1, keyWidth, 1), borderColor);
        spriteBatch.Draw(pixelTexture, new Rectangle(keyX, keyY + 1, 1, keyHeight - 2), borderColor);
        spriteBatch.Draw(pixelTexture, new Rectangle(keyX + keyWidth - 1, keyY + 1, 1, keyHeight - 2), borderColor);

        // Huruf rata tengah horizontal: kiri kotak + (lebar kotak - lebar teks) / 2. Vertikal cukup ditambah PaddingY.
        var textPosition = new Vector2(
            MathF.Round(keyX + ( ( keyWidth - font.MeasureString(key).X ) * 0.5f )),
            keyY + PaddingY
        );
        spriteBatch.DrawString(font, key, textPosition, Text * opacity);
        return keyWidth;
    }
}
