using Matek.Core.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI;

/// <summary>
/// Komponen bar petunjuk kontrol: tiap tombol digambar sebagai key-cap (kotak putih, huruf gelap)
/// lalu nama aksinya, contoh: [W][S][↑][↓] NAVIGATE   [ENTER] SELECT.
/// Dipakai ulang oleh layar mana pun; data hint berasal dari <see cref="ControlHints"/>.
/// </summary>
public static class ControlHintBar
{
    private const int KeyPaddingX = 4;
    private const int KeyPaddingY = 2;
    private const int KeyGapPx = 3;
    private const int ActionGapPx = 7;
    private const int HintGapPx = 22;

    private static readonly Color KeyBackground = new(232, 232, 232);
    private static readonly Color KeyText = new(12, 12, 12);

    /// <summary>Tinggi bar dalam pixel, untuk menempatkannya rata bawah layar.</summary>
    public static int Height(SpriteFont font) => font.LineSpacing + (KeyPaddingY * 2);

    /// <summary>Lebar total bar dalam pixel, untuk memusatkannya secara horizontal.</summary>
    public static float Measure(SpriteFont font, ControlHint[] hints)
    {
        int keyHeight = Height(font);
        float totalWidth = 0f;

        for (int hintIndex = 0; hintIndex < hints.Length; hintIndex++)
        {
            ControlHint hint = hints[hintIndex];
            for (int keyIndex = 0; keyIndex < hint.Keys.Length; keyIndex++)
            {
                totalWidth += KeyCapWidth(font, hint.Keys[keyIndex], keyHeight) + KeyGapPx;
            }

            totalWidth += ActionGapPx - KeyGapPx + font.MeasureString(hint.Action).X;
            if (hintIndex < hints.Length - 1)
            {
                totalWidth += HintGapPx;
            }
        }

        return totalWidth;
    }

    /// <summary>Gambar bar rata tengah di dasar layar dengan jarak <paramref name="bottomMarginPx"/>.</summary>
    public static void DrawCenteredAtBottom(
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont font,
        ControlHint[] hints,
        Viewport viewport,
        int bottomMarginPx)
    {
        var position = new Vector2(
            MathF.Round((viewport.Width - Measure(font, hints)) * 0.5f),
            viewport.Height - bottomMarginPx - Height(font)
        );
        Draw(spriteBatch, pixelTexture, font, hints, position, TerminalTheme.HintText);
    }

    public static void Draw(
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont font,
        ControlHint[] hints,
        Vector2 position,
        Color actionColor)
    {
        float cursorX = position.X;
        int keyHeight = Height(font);

        for (int hintIndex = 0; hintIndex < hints.Length; hintIndex++)
        {
            ControlHint hint = hints[hintIndex];
            for (int keyIndex = 0; keyIndex < hint.Keys.Length; keyIndex++)
            {
                cursorX += DrawKeyCap(spriteBatch, pixelTexture, font, hint.Keys[keyIndex], new Vector2(cursorX, position.Y), keyHeight);
                cursorX += KeyGapPx;
            }

            cursorX += ActionGapPx - KeyGapPx;
            spriteBatch.DrawString(font, hint.Action, new Vector2(cursorX, position.Y + KeyPaddingY), actionColor);
            cursorX += font.MeasureString(hint.Action).X + HintGapPx;
        }
    }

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

        int keyX = (int)MathF.Round(position.X);
        int keyY = (int)MathF.Round(position.Y);
        spriteBatch.Draw(pixelTexture, new Rectangle(keyX, keyY, keyWidth, keyHeight), KeyBackground);

        var textPosition = new Vector2(
            MathF.Round(keyX + ((keyWidth - textSize.X) * 0.5f)),
            keyY + KeyPaddingY
        );
        spriteBatch.DrawString(font, key, textPosition, KeyText);
        return keyWidth;
    }

    // Key-cap minimal persegi agar tombol 1 huruf (W, A, ↑) tidak tampak gepeng
    private static int KeyCapWidth(SpriteFont font, string key, int keyHeight) =>
        Math.Max(keyHeight, (int)MathF.Ceiling(font.MeasureString(key).X) + (KeyPaddingX * 2));
}
