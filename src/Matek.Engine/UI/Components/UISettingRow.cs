using System.Text;
using Matek.Core.Settings;
using Matek.Engine.UI.Theme;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI.Components;

/**
 * Satu baris halaman Settings: label di kiri, kontrol di kanan (UIToggle, UIOptionSelector, UISlider,
 * atau deretan UIKeyCap untuk KEY BINDINGS). Baris Header digambar sebagai judul kelompok kecil bergaris.
 * Baris yang disorot mendapat latar tipis, garis aksen emas di kiri, dan label yang bergeser sedikit ke kanan.
 * Fungsi static ControlRect/SliderRect dipakai juga oleh input mouse, jadi area klik selalu cocok dengan gambar.
 */
public sealed class UISettingRow
{
    // Tinggi baris biasa (UISize.Medium) dan baris judul kelompok (pixel).
    public static readonly int RowHeight = UISizes.Height(UISize.Medium);
    public const int HeaderHeight = 40;
    // Ruang kiri-kanan di dalam baris, lebar area kontrol di kanan, dan lebar teks angka slider (pixel).
    private const int PaddingX = 16;
    private const int ControlWidth = 260;
    private const int SliderValueWidth = 52;
    private const int AccentWidthPx = 3;
    private const string OnText = "ON";
    private const string OffText = "OFF";
    private const string BindingSeparator = "/";

    private readonly UIToggle _toggle = new();
    private readonly UISlider _slider = new();
    // Penampung teks angka slider ("75%") yang dipakai ulang agar tidak membuat string baru tiap frame.
    private readonly StringBuilder _valueBuffer = new(8);

    // Tinggi baris sesuai jenisnya.
    public static int HeightOf(SettingsRow row) => row.Kind == SettingsRowKind.Header ? HeaderHeight : RowHeight;

    // Kotak area kontrol di sisi kanan baris.
    public static Rectangle ControlRect(Rectangle rowBounds) =>
        new(rowBounds.Right - PaddingX - ControlWidth, rowBounds.Y, ControlWidth, rowBounds.Height);

    // Kotak jalur slider di dalam area kontrol (sisa kanan dipakai teks angka).
    public static Rectangle SliderRect(Rectangle rowBounds)
    {
        var control = ControlRect(rowBounds);
        return new Rectangle(control.X, control.Y, control.Width - SliderValueWidth, control.Height);
    }

    /**
     * Menggambar baris. highlight 0..1 = seberapa disorot (animasi), toggleAmount 0..1 = posisi saklar (animasi),
     * hoveredSide = panah pemilih yang ditunjuk mouse (-1/+1, atau 0). Harus di antara spriteBatch.Begin dan End.
     */
    public void Draw(
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont font,
        SpriteFont smallFont,
        SettingsRow row,
        GameSettings settings,
        Rectangle bounds,
        float highlight,
        float toggleAmount,
        int hoveredSide)
    {
        if ( row.Kind == SettingsRowKind.Header )
        {
            DrawHeader(spriteBatch, pixelTexture, smallFont, row.Label, bounds);
            return;
        }

        // Latar sorotan dan garis aksen kiri, kepekatannya mengikuti highlight.
        if ( highlight > 0.01f )
        {
            spriteBatch.Draw(pixelTexture, bounds, UITheme.GoldLight * ( 0.07f * highlight ));
            spriteBatch.Draw(pixelTexture, new Rectangle(bounds.X, bounds.Y, AccentWidthPx, bounds.Height), UITheme.GoldLight * highlight);
        }

        // Label bergeser maksimal 6 pixel ke kanan saat disorot (efek "masuk").
        var textTop = MathF.Round(bounds.Y + ( ( bounds.Height - font.LineSpacing ) * 0.5f ));
        var labelX = MathF.Round(bounds.X + PaddingX + ( 6f * highlight ));
        spriteBatch.DrawString(font, row.Label, new Vector2(labelX, textTop), Color.Lerp(UITheme.GoldMuted, UITheme.GoldLight, highlight));

        var control = ControlRect(bounds);
        switch ( row.Kind )
        {
            case SettingsRowKind.Toggle:
                DrawToggle(spriteBatch, smallFont, control, toggleAmount, highlight);
                break;
            case SettingsRowKind.Choice:
                UIOptionSelector.Draw(spriteBatch, font, control, SettingsCatalog.GetChoiceText(settings, row.Id), highlight, hoveredSide);
                break;
            case SettingsRowKind.Slider:
                DrawSlider(spriteBatch, pixelTexture, smallFont, row.Id, settings, bounds, highlight);
                break;
            case SettingsRowKind.Binding:
                DrawBinding(spriteBatch, pixelTexture, smallFont, row, control, highlight);
                break;
        }
    }

    // Judul kelompok: teks kecil emas redup di bagian bawah baris, diikuti garis tipis sampai tepi kanan.
    private static void DrawHeader(SpriteBatch spriteBatch, Texture2D pixelTexture, SpriteFont smallFont, string label, Rectangle bounds)
    {
        var textTop = bounds.Bottom - smallFont.LineSpacing - 6;
        spriteBatch.DrawString(smallFont, label, new Vector2(bounds.X + PaddingX, textTop), UITheme.GoldDark);
        var lineLeft = bounds.X + PaddingX + ( int )MathF.Ceiling(smallFont.MeasureString(label).X) + 12;
        var lineY = textTop + ( smallFont.LineSpacing / 2 );
        spriteBatch.Draw(pixelTexture, new Rectangle(lineLeft, lineY, Math.Max(0, bounds.Right - PaddingX - lineLeft), 1), UITheme.GoldDark * 0.4f);
    }

    // Saklar rata kanan dengan teks ON/OFF di kirinya.
    private void DrawToggle(SpriteBatch spriteBatch, SpriteFont smallFont, Rectangle control, float toggleAmount, float highlight)
    {
        var toggleX = control.Right - UIToggle.Width;
        var toggleY = control.Center.Y - ( UIToggle.Height / 2 );
        _toggle.Draw(spriteBatch, new Point(toggleX, toggleY), toggleAmount);

        var stateText = toggleAmount >= 0.5f ? OnText : OffText;
        var stateWidth = smallFont.MeasureString(stateText).X;
        var stateTop = MathF.Round(control.Center.Y - ( smallFont.LineSpacing * 0.5f ));
        spriteBatch.DrawString(
            smallFont,
            stateText,
            new Vector2(MathF.Round(toggleX - 10 - stateWidth), stateTop),
            Color.Lerp(UITheme.GoldMuted, UITheme.GoldLight, highlight)
        );
    }

    // Slider di kiri area kontrol, angka persen rata kanan.
    private void DrawSlider(SpriteBatch spriteBatch, Texture2D pixelTexture, SpriteFont smallFont, SettingId id, GameSettings settings, Rectangle rowBounds, float highlight)
    {
        _slider.Draw(spriteBatch, pixelTexture, SliderRect(rowBounds), SettingsCatalog.GetSliderAmount(settings, id), highlight);

        _valueBuffer.Clear();
        _valueBuffer.Append(SettingsCatalog.GetSliderValue(settings, id)).Append('%');
        var control = ControlRect(rowBounds);
        var valueWidth = smallFont.MeasureString(_valueBuffer).X;
        spriteBatch.DrawString(
            smallFont,
            _valueBuffer,
            new Vector2(MathF.Round(control.Right - valueWidth), MathF.Round(control.Center.Y - ( smallFont.LineSpacing * 0.5f ))),
            Color.Lerp(UITheme.GoldMuted, UITheme.GoldLight, highlight)
        );
    }

    /**
     * Deretan key-cap rata kanan: tombol keyboard, garis miring, lalu tombol gamepad.
     * Lebar total dihitung dulu agar deretan bisa diletakkan rata kanan tanpa membuat array baru.
     */
    private static void DrawBinding(SpriteBatch spriteBatch, Texture2D pixelTexture, SpriteFont smallFont, SettingsRow row, Rectangle control, float highlight)
    {
        const int keyGap = 4;
        const int groupGap = 10;
        var keyboardKeys = row.KeyboardKeys ?? [];
        var gamePadKeys = row.GamePadKeys ?? [];
        var separatorWidth = smallFont.MeasureString(BindingSeparator).X;

        var totalWidth = MeasureKeys(smallFont, keyboardKeys, keyGap) + groupGap + separatorWidth + groupGap + MeasureKeys(smallFont, gamePadKeys, keyGap);
        var cursorX = control.Right - totalWidth;
        var keyTop = control.Center.Y - ( UIKeyCap.Height(smallFont) / 2 );
        // Key-cap sedikit redup saat baris tidak disorot agar daftar panjang tidak terlalu ramai.
        var opacity = 0.7f + ( 0.3f * highlight );

        cursorX = DrawKeys(spriteBatch, pixelTexture, smallFont, keyboardKeys, cursorX, keyTop, keyGap, opacity);
        cursorX += groupGap;
        spriteBatch.DrawString(smallFont, BindingSeparator, new Vector2(MathF.Round(cursorX), keyTop + UIKeyCap.PaddingY), UITheme.GoldMuted * opacity);
        cursorX += separatorWidth + groupGap;
        DrawKeys(spriteBatch, pixelTexture, smallFont, gamePadKeys, cursorX, keyTop, keyGap, opacity);
    }

    // Lebar deretan key-cap (pixel) termasuk jarak di antaranya.
    private static float MeasureKeys(SpriteFont font, string[] keys, int keyGap)
    {
        var width = 0f;
        for ( var keyIndex = 0; keyIndex < keys.Length; keyIndex++ )
        {
            width += UIKeyCap.Width(font, keys[keyIndex]) + ( keyIndex > 0 ? keyGap : 0 );
        }

        return width;
    }

    // Menggambar deretan key-cap mulai dari cursorX; mengembalikan posisi X setelah key-cap terakhir.
    private static float DrawKeys(SpriteBatch spriteBatch, Texture2D pixelTexture, SpriteFont font, string[] keys, float cursorX, int top, int keyGap, float opacity)
    {
        for ( var keyIndex = 0; keyIndex < keys.Length; keyIndex++ )
        {
            if ( keyIndex > 0 )
            {
                cursorX += keyGap;
            }

            cursorX += UIKeyCap.Draw(spriteBatch, pixelTexture, font, keys[keyIndex], new Vector2(cursorX, top), opacity);
        }

        return cursorX;
    }
}
