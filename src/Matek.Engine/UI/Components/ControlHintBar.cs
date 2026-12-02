using Matek.Core.Input;
using Matek.Engine.UI.Theme;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI.Components;

/**
 * Bar petunjuk tombol di bagian bawah layar, contohnya: [W][S][UP][DOWN] NAVIGATE   [ENTER] SELECT.
 * Setiap tombol digambar oleh komponen UIKeyCap (kotak bergaris tipis, huruf putih), lalu diikuti nama aksinya.
 * Komponen ini bisa dipakai ulang oleh layar mana pun menggunakan data dari ControlHints.
 * Semua kotaknya digambar dengan meregangkan satu tekstur putih 1x1 pixel, tanpa file gambar PNG.
 */
public static class ControlHintBar
{
    // Jarak antar kotak tombol dalam satu aksi, misalnya antara [W] dan [S] (pixel).
    private const int KeyGapPx = 3;
    // Jarak dari kotak tombol terakhir ke nama aksinya, misalnya dari [DOWN] ke "NAVIGATE" (pixel).
    private const int ActionGapPx = 7;
    // Jarak antar kelompok petunjuk, misalnya dari "NAVIGATE" ke [ENTER] (pixel). Dibuat paling lebar agar jelas terpisah.
    private const int HintGapPx = 22;

    // Tinggi bar dalam pixel = tinggi satu key-cap, dipakai untuk menempatkannya di bawah layar.
    public static int Height(SpriteFont font) => UIKeyCap.Height(font);

    /**
     * Menghitung lebar total seluruh bar petunjuk dalam pixel agar bisa diposisikan tepat di tengah layar.
     * Rumusnya harus sama persis dengan urutan gambar di metode Draw.
     */
    public static float Measure(SpriteFont font, ControlHint[] hints)
    {
        var totalWidth = 0f;

        // Loop luar: tiap kelompok hint (mis. "NAVIGATE").
        for ( var hintIndex = 0; hintIndex < hints.Length; hintIndex++ )
        {
            var hint = hints[hintIndex];
            // Loop dalam: tiap key-cap di kelompok itu, ditambah jarak sesudahnya.
            for ( var keyIndex = 0; keyIndex < hint.Keys.Length; keyIndex++ )
            {
                totalWidth += UIKeyCap.Width(font, hint.Keys[keyIndex]) + KeyGapPx;
            }

            /**
             * Jarak setelah tombol terakhir diganti menjadi ActionGapPx (dikurangi KeyGapPx yang terlanjur ditambahkan),
             * lalu ditambah lebar teks nama aksinya.
             */
            totalWidth += ActionGapPx - KeyGapPx + font.MeasureString(hint.Action).X;
            /**
             * HintGapPx hanya ditambahkan di antara kelompok petunjuk, bukan setelah kelompok terakhir,
             * supaya posisi bar tidak bergeser sedikit ke kiri saat dipusatkan.
             */
            if ( hintIndex < hints.Length - 1 )
            {
                totalWidth += HintGapPx;
            }
        }

        return totalWidth;
    }

    // Menggambar bar petunjuk rata tengah di bagian bawah layar dengan jarak bottomMarginPx dari tepi bawah.
    public static void DrawCenteredAtBottom(
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont font,
        ControlHint[] hints,
        Viewport viewport,
        int bottomMarginPx)
    {
        /**
         * X = (lebar layar - lebar bar) / 2, dibulatkan ke angka bulat agar teks tetap tajam.
         * Y = tinggi layar - jarak bawah - tinggi bar, supaya sisi bawah bar pas di atas margin.
         */
        var position = new Vector2(
            MathF.Round(( viewport.Width - Measure(font, hints) ) * 0.5f),
            viewport.Height - bottomMarginPx - Height(font)
        );
        Draw(spriteBatch, pixelTexture, font, hints, position, UITheme.HintText);
    }

    // Menggambar seluruh bar dari kiri ke kanan mulai dari position, memakai "kursor" X yang terus bergeser maju.
    public static void Draw(
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont font,
        ControlHint[] hints,
        Vector2 position,
        Color actionColor)
    {
        // cursorX mencatat posisi X kosong berikutnya, mirip seperti kursor mesin ketik.
        var cursorX = position.X;

        for ( var hintIndex = 0; hintIndex < hints.Length; hintIndex++ )
        {
            var hint = hints[hintIndex];
            // UIKeyCap.Draw mengembalikan lebar kotak tombol, jadi kursor bisa langsung maju sebesar itu + jaraknya.
            for ( var keyIndex = 0; keyIndex < hint.Keys.Length; keyIndex++ )
            {
                cursorX += UIKeyCap.Draw(spriteBatch, pixelTexture, font, hint.Keys[keyIndex], new Vector2(cursorX, position.Y));
                cursorX += KeyGapPx;
            }

            // Sama seperti di Measure: ganti jarak tombol terakhir dengan jarak ke nama aksi.
            cursorX += ActionGapPx - KeyGapPx;
            // Teks aksi digeser ke bawah sebesar UIKeyCap.PaddingY agar sejajar dengan huruf di dalam kotak tombol.
            spriteBatch.DrawString(font, hint.Action, new Vector2(cursorX, position.Y + UIKeyCap.PaddingY), actionColor);
            // HintGapPx ikut ditambah di kelompok terakhir, tidak masalah karena tidak ada lagi yang digambar sesudahnya.
            cursorX += font.MeasureString(hint.Action).X + HintGapPx;
        }
    }
}
