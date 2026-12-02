using Matek.Core.Input;
using Matek.Engine.UI.Theme;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI.Components;

/**
 * Bar petunjuk tombol di bagian bawah layar, contohnya: [W][S][UP][DOWN] NAVIGATE   [ENTER] SELECT.
 * Setiap tombol digambar sebagai kotak emas dengan huruf gelap, lalu diikuti nama aksinya.
 * Komponen ini bisa dipakai ulang oleh layar mana pun menggunakan data dari ControlHints.
 * Semua kotaknya digambar dengan meregangkan satu tekstur putih 1x1 pixel, tanpa file gambar PNG.
 */
public static class ControlHintBar
{
    // Jarak ruang kiri dan kanan di dalam kotak tombol antara tepi kotak dan huruf (dalam pixel).
    private const int KeyPaddingX = 4;
    // Jarak ruang atas dan bawah di dalam kotak tombol (pixel); tinggi kotak = tinggi baris font + 2 * nilai ini.
    private const int KeyPaddingY = 2;
    // Jarak antar kotak tombol dalam satu aksi, misalnya antara [W] dan [S] (pixel).
    private const int KeyGapPx = 3;
    // Jarak dari kotak tombol terakhir ke nama aksinya, misalnya dari [DOWN] ke "NAVIGATE" (pixel).
    private const int ActionGapPx = 7;
    // Jarak antar kelompok petunjuk, misalnya dari "NAVIGATE" ke [ENTER] (pixel). Dibuat paling lebar agar jelas terpisah.
    private const int HintGapPx = 22;

    // Warna kotak tombol mengikuti tema: latar emas terang dan huruf hampir hitam supaya kontrasnya tinggi.
    private static readonly Color KeyBackground = UITheme.GoldLight;
    private static readonly Color KeyText = UITheme.TextOnGold;

    // Menghitung tinggi bar dalam pixel (tinggi baris font + jarak atas dan bawah) untuk menempatkannya di bawah layar.
    public static int Height(SpriteFont font) => font.LineSpacing + ( KeyPaddingY * 2 );

    /**
     * Menghitung lebar total seluruh bar petunjuk dalam pixel agar bisa diposisikan tepat di tengah layar.
     * Rumusnya harus sama persis dengan urutan gambar di metode Draw.
     */
    public static float Measure(SpriteFont font, ControlHint[] hints)
    {
        var keyHeight = Height(font);
        var totalWidth = 0f;

        // Loop luar: tiap kelompok hint (mis. "NAVIGATE").
        for ( var hintIndex = 0; hintIndex < hints.Length; hintIndex++ )
        {
            var hint = hints[hintIndex];
            // Loop dalam: tiap key-cap di kelompok itu, ditambah jarak sesudahnya.
            for ( var keyIndex = 0; keyIndex < hint.Keys.Length; keyIndex++ )
            {
                totalWidth += KeyCapWidth(font, hint.Keys[keyIndex], keyHeight) + KeyGapPx;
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
        var keyHeight = Height(font);

        for ( var hintIndex = 0; hintIndex < hints.Length; hintIndex++ )
        {
            var hint = hints[hintIndex];
            // DrawKeyCap mengembalikan lebar kotak tombol, jadi kursor bisa langsung maju sebesar itu + jaraknya.
            for ( var keyIndex = 0; keyIndex < hint.Keys.Length; keyIndex++ )
            {
                cursorX += DrawKeyCap(spriteBatch, pixelTexture, font, hint.Keys[keyIndex], new Vector2(cursorX, position.Y), keyHeight);
                cursorX += KeyGapPx;
            }

            // Sama seperti di Measure: ganti jarak tombol terakhir dengan jarak ke nama aksi.
            cursorX += ActionGapPx - KeyGapPx;
            // Teks aksi digeser ke bawah sebesar KeyPaddingY agar sejajar dengan huruf di dalam kotak tombol.
            spriteBatch.DrawString(font, hint.Action, new Vector2(cursorX, position.Y + KeyPaddingY), actionColor);
            // HintGapPx ikut ditambah di kelompok terakhir, tidak masalah karena tidak ada lagi yang digambar sesudahnya.
            cursorX += font.MeasureString(hint.Action).X + HintGapPx;
        }
    }

    /**
     * Menggambar satu kotak tombol: kotak terang dulu, lalu huruf tombol di tengahnya.
     * Mengembalikan lebar kotak (pixel) agar pemanggil tahu seberapa jauh harus menggeser kursor X.
     */
    private static float DrawKeyCap(
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont font,
        string key,
        Vector2 position,
        int keyHeight)
    {
        var textSize = font.MeasureString(key);
        var keyWidth = KeyCapWidth(font, key, keyHeight);

        // Koordinat pojok kotak dibulatkan ke bilangan bulat karena Rectangle hanya menerima int.
        var keyX = ( int )MathF.Round(position.X);
        var keyY = ( int )MathF.Round(position.Y);
        // Tekstur putih 1x1 diregangkan ke ukuran kotak lalu diberi warna KeyBackground.
        spriteBatch.Draw(pixelTexture, new Rectangle(keyX, keyY, keyWidth, keyHeight), KeyBackground);

        /**
         * Huruf dipusatkan secara horizontal di dalam kotak: kiri kotak + (lebar kotak - lebar teks) / 2.
         * Untuk posisi vertikal cukup ditambah KeyPaddingY karena tinggi kotak = tinggi baris + 2 * padding.
         */
        var textPosition = new Vector2(
            MathF.Round(keyX + ( ( keyWidth - textSize.X ) * 0.5f )),
            keyY + KeyPaddingY
        );
        spriteBatch.DrawString(font, key, textPosition, KeyText);
        return keyWidth;
    }

    /**
     * Kotak tombol dibuat minimal berbentuk persegi agar tombol 1 huruf (W, A, S) tidak terlihat gepeng.
     * Lebarnya = nilai terbesar antara tinggi kotak atau lebar teks + padding (dibulatkan ke atas agar huruf tidak terpotong).
     */
    private static int KeyCapWidth(SpriteFont font, string key, int keyHeight) =>
        Math.Max(keyHeight, ( int )MathF.Ceiling(font.MeasureString(key).X) + ( KeyPaddingX * 2 ));
}
