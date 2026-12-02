using Matek.Core.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI;

/// <summary>
/// Komponen bar petunjuk kontrol: tiap tombol digambar sebagai key-cap (kotak putih, huruf gelap)
/// lalu nama aksinya, contoh: [W][S][↑][↓] NAVIGATE   [ENTER] SELECT.
/// Dipakai ulang oleh layar mana pun; data hint berasal dari <see cref="ControlHints"/>.
/// Semua kotak digambar dari satu tekstur 1x1 px, tanpa file PNG.
/// </summary>
public static class ControlHintBar
{
    // Padding horizontal di dalam key-cap antara tepi kotak dan huruf (px).
    private const int KeyPaddingX = 4;
    // Padding vertikal di dalam key-cap (px); tinggi key-cap = LineSpacing + 2 * nilai ini.
    private const int KeyPaddingY = 2;
    // Jarak antar key-cap dalam satu hint, mis. antara [W] dan [S] (px).
    private const int KeyGapPx = 3;
    // Jarak dari key-cap terakhir ke nama aksi, mis. [↓] ke "NAVIGATE" (px).
    private const int ActionGapPx = 7;
    // Jarak antar kelompok hint, mis. "NAVIGATE" ke [ENTER] (px). Paling lebar agar kelompok jelas terpisah.
    private const int HintGapPx = 22;

    // Key-cap: latar hampir putih + huruf hampir hitam, kontras tinggi seperti tombol keyboard fisik.
    private static readonly Color KeyBackground = new(232, 232, 232);
    private static readonly Color KeyText = new(12, 12, 12);

    /// <summary>Tinggi bar dalam pixel, untuk menempatkannya rata bawah layar.</summary>
    /// <param name="font">Font hint.</param>
    /// <returns>LineSpacing font + padding atas &amp; bawah key-cap.</returns>
    public static int Height(SpriteFont font) => font.LineSpacing + (KeyPaddingY * 2);

    /// <summary>Lebar total bar dalam pixel, untuk memusatkannya secara horizontal.</summary>
    /// <param name="font">Font hint.</param>
    /// <param name="hints">Daftar hint yang akan digambar.</param>
    /// <returns>Lebar total (px). Harus memakai rumus yang sama persis dengan <see cref="Draw"/>.</returns>
    public static float Measure(SpriteFont font, ControlHint[] hints)
    {
        int keyHeight = Height(font);
        float totalWidth = 0f;

        // Loop luar: tiap kelompok hint (mis. "NAVIGATE").
        for (int hintIndex = 0; hintIndex < hints.Length; hintIndex++)
        {
            ControlHint hint = hints[hintIndex];
            // Loop dalam: tiap key-cap di kelompok itu, ditambah jarak sesudahnya.
            for (int keyIndex = 0; keyIndex < hint.Keys.Length; keyIndex++)
            {
                totalWidth += KeyCapWidth(font, hint.Keys[keyIndex], keyHeight) + KeyGapPx;
            }

            // Gap key terakhir diganti ActionGap (dikurangi KeyGap yang sudah terlanjur ditambah),
            // lalu ditambah lebar teks nama aksi.
            totalWidth += ActionGapPx - KeyGapPx + font.MeasureString(hint.Action).X;
            // HintGap hanya di antara kelompok, tidak setelah kelompok terakhir,
            // supaya bar tidak bergeser ke kiri saat dipusatkan.
            if (hintIndex < hints.Length - 1)
            {
                totalWidth += HintGapPx;
            }
        }

        return totalWidth;
    }

    /// <summary>Gambar bar rata tengah di dasar layar dengan jarak <paramref name="bottomMarginPx"/>.</summary>
    /// <param name="spriteBatch">Batch yang sudah di-Begin.</param>
    /// <param name="pixelTexture">Tekstur putih 1x1 px untuk kotak key-cap.</param>
    /// <param name="font">Font hint.</param>
    /// <param name="hints">Daftar hint sesuai layar &amp; perangkat input aktif.</param>
    /// <param name="viewport">Ukuran layar.</param>
    /// <param name="bottomMarginPx">Jarak sisi bawah bar ke dasar layar (px).</param>
    public static void DrawCenteredAtBottom(
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont font,
        ControlHint[] hints,
        Viewport viewport,
        int bottomMarginPx)
    {
        // X = (lebar layar - lebar bar) / 2, dibulatkan agar teks tajam.
        // Y = tinggi layar - margin bawah - tinggi bar, sehingga sisi bawah bar tepat di atas margin.
        var position = new Vector2(
            MathF.Round((viewport.Width - Measure(font, hints)) * 0.5f),
            viewport.Height - bottomMarginPx - Height(font)
        );
        Draw(spriteBatch, pixelTexture, font, hints, position, TerminalTheme.HintText);
    }

    /// <summary>
    /// Gambar bar dari kiri ke kanan mulai <paramref name="position"/>, memakai "kursor" X yang terus maju.
    /// </summary>
    /// <param name="spriteBatch">Batch yang sudah di-Begin.</param>
    /// <param name="pixelTexture">Tekstur putih 1x1 px untuk kotak key-cap.</param>
    /// <param name="font">Font hint.</param>
    /// <param name="hints">Daftar hint.</param>
    /// <param name="position">Pojok kiri atas bar.</param>
    /// <param name="actionColor">Warna teks nama aksi.</param>
    public static void Draw(
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont font,
        ControlHint[] hints,
        Vector2 position,
        Color actionColor)
    {
        // cursorX = posisi X berikutnya yang kosong, seperti kursor mesin tik.
        float cursorX = position.X;
        int keyHeight = Height(font);

        for (int hintIndex = 0; hintIndex < hints.Length; hintIndex++)
        {
            ControlHint hint = hints[hintIndex];
            // DrawKeyCap mengembalikan lebar kotak, jadi kursor langsung maju sebesar itu + gap.
            for (int keyIndex = 0; keyIndex < hint.Keys.Length; keyIndex++)
            {
                cursorX += DrawKeyCap(spriteBatch, pixelTexture, font, hint.Keys[keyIndex], new Vector2(cursorX, position.Y), keyHeight);
                cursorX += KeyGapPx;
            }

            // Sama seperti Measure: ganti gap terakhir dengan ActionGap.
            cursorX += ActionGapPx - KeyGapPx;
            // Teks aksi digeser KeyPaddingY ke bawah agar baseline sejajar dengan huruf di dalam key-cap.
            spriteBatch.DrawString(font, hint.Action, new Vector2(cursorX, position.Y + KeyPaddingY), actionColor);
            // HintGap ditambah juga setelah kelompok terakhir; tidak masalah karena tidak ada yang digambar lagi.
            cursorX += font.MeasureString(hint.Action).X + HintGapPx;
        }
    }

    /// <summary>
    /// Gambar satu key-cap: kotak terang lalu label tombol di tengahnya.
    /// </summary>
    /// <param name="spriteBatch">Batch yang sudah di-Begin.</param>
    /// <param name="pixelTexture">Tekstur putih 1x1 px yang di-stretch jadi kotak.</param>
    /// <param name="font">Font label.</param>
    /// <param name="key">Label tombol, mis. "W", "ENTER", "↑".</param>
    /// <param name="position">Pojok kiri atas key-cap.</param>
    /// <param name="keyHeight">Tinggi key-cap (px), sama untuk semua tombol.</param>
    /// <returns>Lebar key-cap (px) agar pemanggil bisa memajukan kursor X.</returns>
    private static float DrawKeyCap(
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont font,
        string key,
        Vector2 position,
        int keyHeight)
    {
        Vector2 textSize = font.MeasureString(key);
        int keyWidth = KeyCapWidth(font, key, keyHeight);

        // Pojok kotak dibulatkan ke pixel utuh; Rectangle memang hanya menerima int.
        int keyX = (int)MathF.Round(position.X);
        int keyY = (int)MathF.Round(position.Y);
        // Tekstur 1x1 putih di-stretch ke ukuran kotak lalu diwarnai KeyBackground.
        spriteBatch.Draw(pixelTexture, new Rectangle(keyX, keyY, keyWidth, keyHeight), KeyBackground);

        // Huruf dipusatkan horizontal di dalam kotak: kiri kotak + (lebar kotak - lebar teks) / 2.
        // Vertikal cukup KeyPaddingY karena tinggi kotak = LineSpacing + 2 * padding.
        var textPosition = new Vector2(
            MathF.Round(keyX + ((keyWidth - textSize.X) * 0.5f)),
            keyY + KeyPaddingY
        );
        spriteBatch.DrawString(font, key, textPosition, KeyText);
        return keyWidth;
    }

    // Key-cap minimal persegi agar tombol 1 huruf (W, A, ↑) tidak tampak gepeng
    // Lebar = maks(tinggi, lebar teks + padding). MathF.Ceiling membulatkan ke atas agar teks tidak terpotong.
    private static int KeyCapWidth(SpriteFont font, string key, int keyHeight) =>
        Math.Max(keyHeight, (int)MathF.Ceiling(font.MeasureString(key).X) + (KeyPaddingX * 2));
}
